using System.ComponentModel;
using System.Diagnostics;
using System.Management;

namespace Inspyct.Core;

public enum ScanKind { Quick = 1, Full = 2, Folder = 3 }

/// <summary>Maneja el antivirus de Windows. Quien analiza y quien borra es Windows, no esta app.</summary>
public static class Antivirus
{
    private const string Scope = @"root\Microsoft\Windows\Defender";

    private static ManagementBaseObject First(string type)
    {
        using var search = new ManagementObjectSearcher(Scope, $"SELECT * FROM {type}");
        using var results = search.Get();
        return results.Cast<ManagementBaseObject>().First();
    }

    private static DateTime? Date(object? value) =>
        value is string { Length: > 0 } text && ManagementDateTimeConverter.ToDateTime(text) is { Year: > 2000 } date ? date : null;

    public static DefenderState State()
    {
        using var s = First("MSFT_MpComputerStatus");
        DateTime? quick = Date(s["QuickScanEndTime"]), full = Date(s["FullScanEndTime"]);
        return new DefenderState(s["AntivirusEnabled"] is true, s["RealTimeProtectionEnabled"] is true, Date(s["AntivirusSignatureLastUpdated"]),
            quick, Took(Date(s["QuickScanStartTime"]), quick), full, Took(Date(s["FullScanStartTime"]), full));

        static TimeSpan? Took(DateTime? start, DateTime? end) => end > start ? end - start : null;
    }

    /// <summary>Termina recién cuando Windows terminó de analizar.</summary>
    public static Task ScanAsync(ScanKind kind, string? path = null)
    {
        if (kind == ScanKind.Folder && !Path.Exists(path)) throw new FileNotFoundException(path);
        return Call("MSFT_MpScan", "Start", input =>
        {
            input["ScanType"] = (byte)kind;
            if (path is not null) input["ScanPath"] = path;
        });
    }

    public static Task UpdateAsync() => Call("MSFT_MpSignature", "Update", _ => { });

    /// <summary>Requiere administrador.</summary>
    public static Task RemoveThreatsAsync() => Call("MSFT_MpThreat", "Remove", null);

    /// <summary>Requiere administrador. Reinicia la computadora.</summary>
    public static Task OfflineScanAsync() => Call("MSFT_MpWDOScan", "Start", null);

    private static Task Call(string type, string method, Action<ManagementBaseObject>? fill) => Task.Factory.StartNew(() =>
    {
        using var target = new ManagementClass(Scope, type, null);
        ManagementBaseObject? input = null;
        if (fill is not null) { input = target.GetMethodParameters(method); if (input is not null) fill(input); }
        try
        {
            using var output = target.InvokeMethod(method, input, null);
            var code = Convert.ToInt32(output?["ReturnValue"] ?? 0);
            if (code != 0) throw new Win32Exception(code);
        }
        catch (ManagementException e) when (Reason(e) is { Length: > 0 } reason)
        {
            throw new InvalidOperationException(reason, e);
        }
    }, TaskCreationOptions.LongRunning);

    /// <summary>El motivo que da Windows, como "Ya hay un examen en curso". El mensaje común del error no se entiende.</summary>
    private static string? Reason(ManagementException error)
    {
        try { return (error.ErrorInformation?["Message"] as string)?.Trim(); }
        catch (ManagementException) { return null; } // Ese error no trae motivo.
    }

    /// <summary>Requiere administrador.</summary>
    public static void Cancel()
    {
        var folder = Windows.Reg.String(Windows.Reg.Machine, @"SOFTWARE\Microsoft\Windows Defender", "InstallLocation");
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(folder, "MpCmdRun.exe"), "-Scan -Cancel") { CreateNoWindow = true, UseShellExecute = false })!;
        process.WaitForExit(15000);
        if (!process.HasExited || process.ExitCode != 0) throw new InvalidOperationException($"MpCmdRun: {(process.HasExited ? process.ExitCode : -1)}");
    }

    public static IReadOnlyList<Threat> Threats()
    {
        var when = new Dictionary<long, DateTime?>();
        using (var search = new ManagementObjectSearcher(Scope, "SELECT ThreatID, InitialDetectionTime FROM MSFT_MpThreatDetection"))
        using (var results = search.Get())
            foreach (var d in results)
                using (d) when[Convert.ToInt64(d["ThreatID"])] = Date(d["InitialDetectionTime"]);

        using var threats = new ManagementObjectSearcher(Scope, "SELECT * FROM MSFT_MpThreat");
        using var list = threats.Get();
        return [.. list.Cast<ManagementBaseObject>().Select(t =>
        {
            var id = Convert.ToInt64(t["ThreatID"]);
            return new Threat(id, t["ThreatName"] as string ?? "?", Convert.ToInt32(t["SeverityID"] ?? 0), t["IsActive"] is true,
                [.. (t["Resources"] as string[] ?? []).Select(CleanResource)], when.GetValueOrDefault(id));
        })];
    }

    /// <summary>"file:_C:\algo.exe" pasa a "C:\algo.exe".</summary>
    internal static string CleanResource(string resource) => resource.IndexOf(":_", StringComparison.Ordinal) is > 0 and var i ? resource[(i + 2)..] : resource;
}
