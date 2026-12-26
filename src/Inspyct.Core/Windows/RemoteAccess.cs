using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Inspyct.Core.Windows;

/// <summary>TeamViewer, AnyDesk y similares; Escritorio remoto y los demás accesos de Windows.</summary>
public static partial class RemoteAccess
{
    private sealed record ToolSpec(string Id, string Name, string[] Processes, string[] Services, string[] Apps, bool AlwaysOn);

    private static readonly ToolSpec[] Specs = LoadSpecs();

    private static ToolSpec[] LoadSpecs()
    {
        using var stream = typeof(RemoteAccess).Assembly.GetManifestResourceStream("Data.remote-tools.json")!;
        return JsonSerializer.Deserialize<ToolSpec[]>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }

    private static readonly string ProgramData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    private static readonly string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    internal static bool Matches(string pattern, string text) => pattern.EndsWith('*')
        ? text.StartsWith(pattern[..^1], StringComparison.OrdinalIgnoreCase)
        : text.Equals(pattern, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<RemoteTool> Tools(IReadOnlyList<InstalledApp> apps)
    {
        var services = ServiceNames();
        var processes = new List<(string Name, int Id)>();
        foreach (var process in Process.GetProcesses())
            using (process) processes.Add((process.ProcessName, process.Id));

        var tools = new List<RemoteTool>();
        foreach (var spec in Specs)
        {
            var app = apps.FirstOrDefault(a => spec.Apps.Any(p => Matches(p, a.Name)));
            var service = services.FirstOrDefault(s => spec.Services.Any(p => Matches(p, s)));
            var process = processes.FirstOrDefault(p => spec.Processes.Any(n => Matches(n, p.Name)));
            var log = FindLog(spec.Id, app);
            if (app is null && service is null && process.Name is null && log is null) continue;

            var servicePath = service is null ? "" : CommandLine.Parse(Reg.String(Reg.Machine, $@"SYSTEM\CurrentControlSet\Services\{service}", "ImagePath")).Program;
            var path = servicePath.Length > 0 ? servicePath : process.Name is not null ? Programs.PathOf(process.Id) : app?.Location;
            tools.Add(new RemoteTool(spec.Id, spec.Name, process.Name is not null,
                (spec.AlwaysOn && service is not null) || HasFixedPassword(spec.Id), path, log, log is null ? [] : ReadLog(spec, log)));
        }
        return tools;
    }

    private static string[] ServiceNames()
    {
        using var key = Reg.Open(Reg.Machine, @"SYSTEM\CurrentControlSet\Services");
        return key?.GetSubKeyNames() ?? [];
    }

    /// <summary>Una clave fija deja entrar aunque no haya nadie sentado adelante.</summary>
    private static bool HasFixedPassword(string tool)
    {
        if (tool == "teamviewer")
            return new[] { Reg.Machine, Reg.Machine32 }.Any(root => new[] { "PermanentPassword", "SecurityPasswordAES", "OwningManagerAccountName" }
                .Any(name => Reg.Value(root, @"SOFTWARE\TeamViewer", name) is string { Length: > 0 } or byte[] { Length: > 0 }));
        if (tool == "anydesk")
            return new[] { ProgramData, Roaming }.SelectMany(f => new[] { "system.conf", "service.conf" }.Select(n => Path.Combine(f, "AnyDesk", n)))
                .Any(f => ReadShared(f) is { } text && AnyDeskPassword().IsMatch(text));
        return false;
    }

    [GeneratedRegex(@"^ad\.(anynet\.pwd_hash|security\.permission_profiles\._unattended_access\.pwd)=\S+", RegexOptions.Multiline)]
    private static partial Regex AnyDeskPassword();

    private static string? FindLog(string tool, InstalledApp? app)
    {
        var programs = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }.Select(Environment.GetFolderPath);
        IEnumerable<string> places = tool switch
        {
            "teamviewer" => [.. programs.Select(p => Path.Combine(p, "TeamViewer", "Connections_incoming.txt")),
                Path.Combine(app?.Location is { Length: > 0 } l ? l : ProgramData, "Connections_incoming.txt")],
            "anydesk" => [Path.Combine(ProgramData, "AnyDesk", "connection_trace.txt"), Path.Combine(Roaming, "AnyDesk", "connection_trace.txt")],
            _ => [],
        };
        return places.FirstOrDefault(File.Exists);
    }

    private static string? ReadShared(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private static IReadOnlyList<RemoteSession> ReadLog(ToolSpec spec, string path)
    {
        var text = ReadShared(path) ?? "";
        return spec.Id == "teamviewer" ? ParseTeamViewer(text) : ParseAnyDesk(text);
    }

    [GeneratedRegex(@"\d{2}-\d{2}-\d{4} \d{2}:\d{2}:\d{2}")]
    private static partial Regex TeamViewerDate();

    /// <summary>Una línea por conexión, separada por tabulaciones: ID, nombre, inicio, fin... Las horas están en UTC.</summary>
    internal static IReadOnlyList<RemoteSession> ParseTeamViewer(string text)
    {
        var sessions = new List<RemoteSession>();
        foreach (var line in text.Replace("\0", "").Split('\n'))
        {
            var dates = TeamViewerDate().Matches(line);
            if (dates.Count == 0 || Utc(dates[0].Value, "dd-MM-yyyy HH:mm:ss") is not { } start) continue;
            var who = line[..dates[0].Index].Split('\t', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            sessions.Add(new RemoteSession("TeamViewer", start, dates.Count > 1 ? Utc(dates[1].Value, "dd-MM-yyyy HH:mm:ss") : null,
                who.Length > 1 ? $"{who[1]} ({who[0]})" : who.FirstOrDefault() ?? "?"));
        }
        return sessions;
    }

    [GeneratedRegex(@"^\s*Incoming\s+(\d{4}-\d{2}-\d{2}), (\d{2}:\d{2})\s+(\S+)\s+(.*)$", RegexOptions.Multiline)]
    private static partial Regex AnyDeskLine();

    /// <summary>"Incoming  2026-01-31, 14:05  User  123456789  123456789". "REJECTED" quiere decir que no entró.</summary>
    internal static IReadOnlyList<RemoteSession> ParseAnyDesk(string text) =>
        [.. AnyDeskLine().Matches(text.Replace("\0", "").Replace("\r", ""))
            .Where(m => !m.Groups[3].Value.Equals("REJECTED", StringComparison.OrdinalIgnoreCase))
            .Select(m => (Start: Utc($"{m.Groups[1].Value} {m.Groups[2].Value}", "yyyy-MM-dd HH:mm"),
                Who: m.Groups[4].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "?"))
            .Where(s => s.Start is not null).Select(s => new RemoteSession("AnyDesk", s.Start!.Value, null, s.Who))];

    private static DateTime? Utc(string text, string format) =>
        DateTime.TryParseExact(text, format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? date : null;

    private const string TerminalServer = @"SYSTEM\CurrentControlSet\Control\Terminal Server";

    public static RemoteDesktopState RemoteDesktop() => new(
        Reg.Number(Reg.Machine, TerminalServer, "fDenyTSConnections") == 0,
        Reg.Number(Reg.Machine, TerminalServer + @"\WinStations\RDP-Tcp", "UserAuthentication") == 1,
        Events.RemoteDesktopSessions());

    public static bool RemoteAssistance() => Reg.Number(Reg.Machine, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp") == 1;

    /// <summary>Administración remota de Windows y servidor SSH: útiles en empresas, raros en una casa.</summary>
    public static IReadOnlyList<ServiceState> RemoteServices()
    {
        var found = new List<ServiceState>();
        foreach (var (name, title) in new[] { ("WinRM", "Windows Remote Management (WinRM)"), ("sshd", "OpenSSH Server"), ("RemoteRegistry", "Remote Registry") })
        {
            if (Reg.Number(Reg.Machine, $@"SYSTEM\CurrentControlSet\Services\{name}", "Start") is not { } start) continue;
            using var search = new System.Management.ManagementObjectSearcher(@"root\cimv2", $"SELECT State FROM Win32_Service WHERE Name='{name}'");
            using var results = search.Get();
            var running = results.Cast<System.Management.ManagementBaseObject>().Any(o => o["State"] as string == "Running");
            found.Add(new ServiceState(name, title, running, start == 2));
        }
        return found;
    }
}
