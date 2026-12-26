using System.Text.Json;
using Microsoft.Win32;

namespace Inspyct.Core.Windows;

/// <summary>Extensiones y permisos de Chrome, Edge y Firefox. No lee historial, claves ni cookies.</summary>
public static class Browsers
{
    private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    public static BrowserData Read()
    {
        var data = new Collector();
        Chromium(data, "Chrome", Path.Combine(Local, "Google", "Chrome", "User Data"));
        Chromium(data, "Edge", Path.Combine(Local, "Microsoft", "Edge", "User Data"));
        Firefox(data, Path.Combine(Roaming, "Mozilla", "Firefox", "Profiles"));
        foreach (var (browser, path) in new[] { ("Chrome", @"Google\Chrome"), ("Edge", @"Microsoft\Edge"), ("Firefox", @"Mozilla\Firefox") })
            foreach (var root in new[] { Reg.Machine, Reg.User })
                Policies(data, browser, root, @"SOFTWARE\Policies\" + path);
        return data.ToData();
    }

    internal sealed class Collector
    {
        public readonly List<string> Browsers = [];
        public readonly List<BrowserExtension> Extensions = [];
        public readonly List<SitePermission> Permissions = [];
        public readonly List<BrowserPolicy> Policies = [];
        public readonly List<string> Unreadable = [];
        public BrowserData ToData() => new(Browsers, Extensions, Permissions, Policies, Unreadable);
    }

    private static JsonDocument Open(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return JsonDocument.Parse(stream);
    }

    private static JsonElement? Get(JsonElement? element, params string[] path)
    {
        foreach (var name in path)
        {
            if (element is not { ValueKind: JsonValueKind.Object } current || !current.TryGetProperty(name, out var next)) return null;
            element = next;
        }
        return element;
    }

    private static string Str(JsonElement? element) => element is { ValueKind: JsonValueKind.String } s ? s.GetString()! : "";

    internal static void Chromium(Collector data, string browser, string folder)
    {
        if (!Directory.Exists(folder)) return;
        var profiles = Directory.EnumerateDirectories(folder).Where(p => File.Exists(Path.Combine(p, "Preferences"))
            && Path.GetFileName(p) is not ("System Profile" or "Guest Profile")).ToList();
        if (profiles.Count == 0) return;
        data.Browsers.Add(browser);
        foreach (var profile in profiles)
        {
            var name = Path.GetFileName(profile);
            try
            {
                using var preferences = Open(Path.Combine(profile, "Preferences"));
                foreach (var (key, kind) in new[] { ("notifications", SitePermissionKind.Notifications), ("media_stream_camera", SitePermissionKind.Camera), ("media_stream_mic", SitePermissionKind.Microphone) })
                    if (Get(preferences.RootElement, "profile", "content_settings", "exceptions", key) is { ValueKind: JsonValueKind.Object } sites)
                        foreach (var site in sites.EnumerateObject())
                            if (Get(site.Value, "setting") is { ValueKind: JsonValueKind.Number } setting && setting.GetInt32() == 1)
                                data.Permissions.Add(new SitePermission(browser, name, kind, CleanSite(site.Name)));

                // En Windows, las extensiones suelen estar en el archivo protegido.
                foreach (var file in new[] { "Preferences", "Secure Preferences" }.Select(f => Path.Combine(profile, f)).Where(File.Exists))
                {
                    using var source = Open(file);
                    if (Get(source.RootElement, "extensions", "settings") is not { ValueKind: JsonValueKind.Object } settings) continue;
                    foreach (var entry in settings.EnumerateObject())
                        if (ReadExtension(browser, name, profile, entry) is { } extension) data.Extensions.Add(extension);
                }
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { data.Unreadable.Add($"{browser} ({name})"); }
        }
    }

    internal static string CleanSite(string pattern)
    {
        var site = pattern.Split(',')[0].Replace("[*.]", "");
        return Uri.TryCreate(site, UriKind.Absolute, out var uri) && uri.Host.Length > 0 ? uri.Host : site;
    }

    private static BrowserExtension? ReadExtension(string browser, string profileName, string profile, JsonProperty entry)
    {
        var location = Get(entry.Value, "location") is { ValueKind: JsonValueKind.Number } l ? l.GetInt32() : 0;
        // 5 y 10 vienen adentro del navegador.
        if (location is 0 or 5 or 10) return null;
        var path = Str(Get(entry.Value, "path"));
        var folder = path.Length == 0 ? "" : Path.IsPathFullyQualified(path) ? path : Path.Combine(profile, "Extensions", path);
        JsonDocument? file = null;
        try
        {
            var manifest = Get(entry.Value, "manifest");
            if (manifest is null && File.Exists(Path.Combine(folder, "manifest.json")))
            {
                file = Open(Path.Combine(folder, "manifest.json"));
                manifest = file.RootElement;
            }
            if (manifest is null || Get(manifest, "theme") is not null) return null;

            var update = Str(Get(manifest, "update_url"));
            var store = Get(entry.Value, "from_webstore") is { ValueKind: JsonValueKind.True }
                || (Uri.TryCreate(update, UriKind.Absolute, out var uri) && (uri.Host is "clients2.google.com" or "edge.microsoft.com"));
            var origin = location switch
            {
                4 or 8 => ExtensionOrigin.Folder,
                7 or 9 => ExtensionOrigin.Forced,
                _ => store ? ExtensionOrigin.Store : ExtensionOrigin.OutsideStore,
            };
            var reasons = Get(entry.Value, "disable_reasons");
            var disabled = reasons is { ValueKind: JsonValueKind.Number } r ? r.GetInt32() != 0 : reasons is { ValueKind: JsonValueKind.Array } a && a.GetArrayLength() > 0;
            if (Get(entry.Value, "state") is { ValueKind: JsonValueKind.Number } state && state.GetInt32() == 0) disabled = true;
            return new BrowserExtension(browser, profileName, entry.Name, Translate(Str(Get(manifest, "name")), manifest, folder, entry.Name), !disabled, origin, ReadsEverySite(manifest));
        }
        finally { file?.Dispose(); }
    }

    /// <summary>Algunos nombres son una clave de traducción, como "__MSG_appName__".</summary>
    private static string Translate(string name, JsonElement? manifest, string folder, string id)
    {
        if (!name.StartsWith("__MSG_", StringComparison.Ordinal)) return name.Length == 0 ? id : name;
        var file = Path.Combine(folder, "_locales", Str(Get(manifest, "default_locale")), "messages.json");
        if (!File.Exists(file)) return id;
        try
        {
            using var messages = Open(file);
            var key = name[6..].TrimEnd('_');
            foreach (var message in messages.RootElement.EnumerateObject())
                if (message.Name.Equals(key, StringComparison.OrdinalIgnoreCase)) return Str(Get(message.Value, "message"));
        }
        catch (JsonException) { }
        return id;
    }

    private static bool ReadsEverySite(JsonElement? manifest)
    {
        IEnumerable<string> List(JsonElement? e) => e is { ValueKind: JsonValueKind.Array } a ? a.EnumerateArray().Select(i => Str(i)) : [];
        var scripts = Get(manifest, "content_scripts") is { ValueKind: JsonValueKind.Array } s ? s.EnumerateArray().SelectMany(c => List(Get(c, "matches"))) : [];
        return List(Get(manifest, "permissions")).Concat(List(Get(manifest, "host_permissions"))).Concat(scripts).Any(IsEverySite);
    }

    private static bool IsEverySite(string pattern) => pattern is "<all_urls>" or "*://*/*" or "http://*/*" or "https://*/*" or "*://*/" or "http://*/" or "https://*/";

    internal static void Firefox(Collector data, string folder)
    {
        if (!Directory.Exists(folder)) return;
        var profiles = Directory.EnumerateDirectories(folder).Where(p => File.Exists(Path.Combine(p, "extensions.json"))).ToList();
        if (profiles.Count == 0) return;
        data.Browsers.Add("Firefox");
        foreach (var profile in profiles)
        {
            var name = Path.GetFileName(profile);
            try
            {
                using var file = Open(Path.Combine(profile, "extensions.json"));
                foreach (var addon in Get(file.RootElement, "addons") is { ValueKind: JsonValueKind.Array } list ? list.EnumerateArray() : default)
                {
                    if (Str(Get(addon, "type")) != "extension") continue;
                    var location = Str(Get(addon, "location"));
                    if (location.StartsWith("app-builtin", StringComparison.Ordinal) || location.StartsWith("app-system", StringComparison.Ordinal)) continue;
                    var signed = Get(addon, "signedState") is { ValueKind: JsonValueKind.Number } n ? n.GetInt32() : 0;
                    var origin = location == "app-temporary" ? ExtensionOrigin.Folder
                        : Get(addon, "foreignInstall") is { ValueKind: JsonValueKind.True } || signed <= 0 ? ExtensionOrigin.OutsideStore : ExtensionOrigin.Store;
                    var origins = Get(addon, "userPermissions", "origins") is { ValueKind: JsonValueKind.Array } o ? o.EnumerateArray().Select(i => Str(i)) : [];
                    data.Extensions.Add(new BrowserExtension("Firefox", name, Str(Get(addon, "id")), Str(Get(addon, "defaultLocale", "name")),
                        Get(addon, "active") is { ValueKind: JsonValueKind.True }, origin, origins.Any(IsEverySite)));
                }
                var permissions = Path.Combine(profile, "permissions.sqlite");
                if (!File.Exists(permissions)) continue;
                foreach (var row in Sqlite.Read(permissions, "SELECT origin, type FROM moz_perms WHERE permission=1 AND type IN ('desktop-notification','camera','microphone')"))
                    data.Permissions.Add(new SitePermission("Firefox", name, row[1] switch
                    {
                        "camera" => SitePermissionKind.Camera,
                        "microphone" => SitePermissionKind.Microphone,
                        _ => SitePermissionKind.Notifications,
                    }, CleanSite(row[0])));
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { data.Unreadable.Add($"Firefox ({name})"); }
        }
    }

    private static void Policies(Collector data, string browser, RegistryKey root, string path, string prefix = "")
    {
        using var key = Reg.Open(root, path);
        if (key is null) return;
        foreach (var name in key.GetValueNames())
            data.Policies.Add(new BrowserPolicy(browser, prefix + name, key.GetValue(name)?.ToString() ?? "", prefix.StartsWith("ExtensionInstallForcelist", StringComparison.OrdinalIgnoreCase)));
        foreach (var child in key.GetSubKeyNames()) Policies(data, browser, root, $@"{path}\{child}", $@"{prefix}{child}\");
    }
}
