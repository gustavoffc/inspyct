using System.Management;
using System.Runtime.InteropServices;
using Inspyct.Core.Windows;
using Microsoft.Win32;

namespace Inspyct.Core;

/// <summary>El cambio ya no se puede hacer o deshacer porque lo que había que tocar no está más.</summary>
public sealed class FixTargetGoneException(string target) : Exception(target);

/// <summary>Los únicos cambios que la app sabe hacer. Todos devuelven el estado anterior para poder deshacerlos.</summary>
public static class Fixes
{
    public static bool NeedsAdmin(FixRequest r) => r.Kind switch
    {
        FixKind.Proxy => false,
        FixKind.StartupItem => Enum.Parse<StartSource>(r.Target) is not (StartSource.RunUser or StartSource.StartupUser),
        _ => true,
    };

    public static string Apply(FixRequest r)
    {
        switch (r.Kind)
        {
            case FixKind.StartupItem:
            {
                var (key, name) = Approved(r);
                using (key)
                {
                    var before = key.GetValue(name) as byte[];
                    // 3 es "apagado"; los otros bytes son la fecha, igual que hace el Administrador de tareas.
                    key.SetValue(name, (byte[])[3, 0, 0, 0, .. BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc())], RegistryValueKind.Binary);
                    return before is null ? "" : Convert.ToBase64String(before);
                }
            }
            case FixKind.ScheduledTask:
            {
                var task = FindTask(r.Target);
                bool before = task.Enabled;
                task.Enabled = false;
                return $"{before}";
            }
            case FixKind.Service:
            {
                using var key = ServiceKey(r.Target);
                var before = key.GetValue("Start") is int start ? start : throw new FixTargetGoneException(r.Target);
                GuardService(r.Target);
                ServiceMethod(r.Target, "ChangeStartMode", "Disabled");
                ServiceMethod(r.Target, "StopService", null);
                return $"{before}";
            }
            case FixKind.RemoteDesktop: return SetNumber(@"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", 1);
            case FixKind.RemoteAssistance: return SetNumber(@"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0);
            case FixKind.Guest: return SetGuest(false);
            case FixKind.Firewall:
            {
                var profile = int.Parse(r.Target);
                var before = Network.FirewallProfiles()[profile];
                Network.SetFirewall(profile, true);
                return $"{before}";
            }
            case FixKind.Exclusion: Exclusion("Remove", r); return "True";
            case FixKind.Proxy:
            {
                using var key = Registry.CurrentUser.CreateSubKey(Network.InternetSettings);
                var before = $"{key.GetValue("ProxyEnable") ?? 0}|{key.GetValue("AutoConfigURL")}";
                key.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);
                key.DeleteValue("AutoConfigURL", false);
                return before;
            }
            default: throw new ArgumentOutOfRangeException(nameof(r));
        }
    }

    public static void Undo(FixRequest r, string before)
    {
        switch (r.Kind)
        {
            case FixKind.StartupItem:
            {
                var (key, name) = Approved(r);
                using (key)
                {
                    if (before.Length == 0) key.DeleteValue(name, false);
                    else key.SetValue(name, Convert.FromBase64String(before), RegistryValueKind.Binary);
                }
                break;
            }
            case FixKind.ScheduledTask: FindTask(r.Target).Enabled = bool.Parse(before); break;
            case FixKind.Service:
                ServiceKey(r.Target).Dispose();
                ServiceMethod(r.Target, "ChangeStartMode", int.Parse(before) switch { 2 => "Automatic", 3 => "Manual", _ => "Disabled" });
                if (before == "2") ServiceMethod(r.Target, "StartService", null);
                break;
            case FixKind.RemoteDesktop: SetNumber(@"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", int.Parse(before)); break;
            case FixKind.RemoteAssistance: SetNumber(@"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", int.Parse(before)); break;
            case FixKind.Guest: SetGuest(bool.Parse(before)); break;
            case FixKind.Firewall: Network.SetFirewall(int.Parse(r.Target), bool.Parse(before)); break;
            case FixKind.Exclusion: Exclusion("Add", r); break;
            case FixKind.Proxy:
            {
                using var key = Registry.CurrentUser.CreateSubKey(Network.InternetSettings);
                var parts = before.Split('|', 2);
                key.SetValue("ProxyEnable", int.Parse(parts[0]), RegistryValueKind.DWord);
                if (parts[1].Length > 0) key.SetValue("AutoConfigURL", parts[1]);
                break;
            }
            default: throw new ArgumentOutOfRangeException(nameof(r));
        }
    }

    private static (RegistryKey Key, string Name) Approved(FixRequest r)
    {
        var place = Autoruns.ApprovedPlace(Enum.Parse<StartSource>(r.Target)) ?? throw new ArgumentException(r.Target);
        return (place.Root.CreateSubKey(place.Path), r.Extra);
    }

    private static dynamic FindTask(string path)
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        try { return service.GetFolder("\\").GetTask(path); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or COMException) { throw new FixTargetGoneException(path); }
    }

    private static RegistryKey ServiceKey(string name) =>
        Reg.Open(Reg.Machine, $@"SYSTEM\CurrentControlSet\Services\{name}") ?? throw new FixTargetGoneException(name);

    /// <summary>Apagar un servicio propio de Windows puede dejar la computadora sin arrancar. Solo se permiten los de acceso remoto.</summary>
    private static void GuardService(string name)
    {
        if (name is "WinRM" or "sshd" or "RemoteRegistry") return;
        var program = CommandLine.Parse(Reg.String(Reg.Machine, $@"SYSTEM\CurrentControlSet\Services\{name}", "ImagePath")).Program;
        if (Signatures.Check(program).IsMicrosoft) throw new InvalidOperationException($"Windows service: {name}");
    }

    private static void ServiceMethod(string name, string method, string? mode)
    {
        using var service = new ManagementObject(@"root\cimv2", $"Win32_Service.Name='{name.Replace("\\", "\\\\").Replace("'", "\\'")}'", null);
        using var input = mode is null ? null : service.GetMethodParameters(method);
        if (input is not null) input["StartMode"] = mode;
        using var output = service.InvokeMethod(method, input, null);
        var code = Convert.ToInt32(output["ReturnValue"]);
        // 5, 6 y 10: ya estaba parado o andando.
        if (code is not (0 or 5 or 6 or 10)) throw new InvalidOperationException($"{method} {name}: {code}");
    }

    private static string SetNumber(string path, string name, int value)
    {
        using var key = Reg.Machine.OpenSubKey(path, true) ?? throw new FixTargetGoneException(path);
        var before = key.GetValue(name) as int? ?? 0;
        key.SetValue(name, value, RegistryValueKind.DWord);
        return $"{before}";
    }

    private static string SetGuest(bool enabled)
    {
        using var search = new ManagementObjectSearcher(@"root\cimv2", "SELECT * FROM Win32_UserAccount WHERE LocalAccount=TRUE");
        using var results = search.Get();
        var guest = results.Cast<ManagementObject>().FirstOrDefault(u => (u["SID"] as string)?.EndsWith("-501", StringComparison.Ordinal) == true)
            ?? throw new FixTargetGoneException("Guest");
        var before = guest["Disabled"] is false;
        guest["Disabled"] = !enabled;
        guest.Put();
        return $"{before}";
    }

    private static readonly string[] ExclusionProperties = ["ExclusionPath", "ExclusionProcess", "ExclusionExtension"];

    private static void Exclusion(string method, FixRequest r)
    {
        if (!ExclusionProperties.Contains(r.Extra)) throw new ArgumentException(r.Extra);
        using var preferences = new ManagementClass(@"root\Microsoft\Windows\Defender", "MSFT_MpPreference", null);
        using var input = preferences.GetMethodParameters(method);
        input[r.Extra] = new[] { r.Target };
        using var output = preferences.InvokeMethod(method, input, null);
        if (Convert.ToInt32(output?["ReturnValue"] ?? 0) is not 0 and var code) throw new System.ComponentModel.Win32Exception(code);
    }

    /// <summary>Requiere administrador: es lo que lee la copia con permisos.</summary>
    public static AdminData ReadAdminData()
    {
        var (signIns, since) = Events.SignIns();
        using var search = new ManagementObjectSearcher(@"root\Microsoft\Windows\Defender", $"SELECT {string.Join(", ", ExclusionProperties)} FROM MSFT_MpPreference");
        IReadOnlyList<AntivirusExclusion> exclusions;
        try
        {
            using var results = search.Get();
            exclusions = [.. results.Cast<ManagementBaseObject>()
                .SelectMany(p => ExclusionProperties.SelectMany(name => (p[name] as string[] ?? []).Select(value => new AntivirusExclusion(name, value))))];
        }
        catch (ManagementException) { exclusions = []; } // Otro antivirus instalado: no hay nada que mirar en este.
        return new AdminData(signIns, since, Events.UsersCreated(), exclusions);
    }
}
