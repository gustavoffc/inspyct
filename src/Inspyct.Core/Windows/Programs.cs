using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Inspyct.Core.Windows;

/// <summary>Programas instalados y programas abiertos.</summary>
public static class Programs
{
    public static IReadOnlyList<InstalledApp> Installed()
    {
        const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        var apps = new List<InstalledApp>();
        foreach (var root in new[] { Reg.Machine, Reg.Machine32, Reg.User })
        {
            using var list = Reg.Open(root, path);
            foreach (var name in list?.GetSubKeyNames() ?? [])
            {
                using var key = Reg.Open(list!, name);
                if (key?.GetValue("DisplayName") is not string title || title.Length == 0) continue;
                if (key.GetValue("SystemComponent") is 1) continue;
                apps.Add(new InstalledApp(title.Trim(), key.GetValue("Publisher") as string ?? "", key.GetValue("DisplayVersion") as string ?? "",
                    Date(key.GetValue("InstallDate") as string), key.GetValue("InstallLocation") as string ?? ""));
            }
        }
        return [.. apps.DistinctBy(a => (a.Name, a.Version))];
    }

    private static DateTime? Date(string? text) =>
        DateTime.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    /// <summary>Todos los programas abiertos. La firma se mira solo donde importa: carpetas temporales y Descargas.</summary>
    public static IReadOnlyList<RunningProgram> Running()
    {
        var list = new List<RunningProgram>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                // inSPYct no tiene firma y suele abrirse desde Descargas: no hace falta que se denuncie a sí mismo.
                if (PathOf(process.Id) is not { } path || path.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) continue;
                var program = Rules.RiskyPlaces.Contains(path) ? Signatures.Describe(path) : new Program(path, new Signature(SignatureState.Unreadable));
                list.Add(new RunningProgram(process.Id, program));
            }
        }
        return list;
    }

    public static string? PathOf(int pid)
    {
        var handle = OpenProcess(0x1000, false, pid);
        if (handle == 0) return null;
        try
        {
            var buffer = new StringBuilder(1024);
            var size = buffer.Capacity;
            return QueryFullProcessImageName(handle, 0, buffer, ref size) ? buffer.ToString() : null;
        }
        finally { CloseHandle(handle); }
    }

    /// <summary>Nombre para mostrar: la descripción que trae el programa o, si no tiene, el del archivo.</summary>
    public static string FriendlyName(string path)
    {
        try
        {
            if (File.Exists(path) && FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is { Length: > 0 } description) return description;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        return Path.GetFileNameWithoutExtension(path);
    }

    [DllImport("kernel32.dll")]
    private static extern nint OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(nint process, uint flags, StringBuilder name, ref int size);
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);
}
