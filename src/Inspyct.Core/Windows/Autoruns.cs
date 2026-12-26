using System.Management;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using Microsoft.Win32;

namespace Inspyct.Core.Windows;

/// <summary>Todo lo que arranca solo, y los trucos menos conocidos para arrancar sin que se note.</summary>
public static class Autoruns
{
    internal const string RunPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    internal const string ApprovedPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    public static IReadOnlyList<Autorun> Read() => [.. RunKeys(), .. StartupFolders(), .. Services(), .. Tasks()];

    private static IEnumerable<Autorun> RunKeys()
    {
        (RegistryKey Root, string Path, StartSource Source)[] places =
        [
            (Reg.User, RunPath, StartSource.RunUser),
            (Reg.Machine, RunPath, StartSource.RunMachine),
            (Reg.Machine32, RunPath, StartSource.RunMachine32),
            (Reg.User, RunPath + "Once", StartSource.RunOnce),
            (Reg.Machine, RunPath + "Once", StartSource.RunOnce),
        ];
        foreach (var (root, path, source) in places)
        {
            using var key = Reg.Open(root, path);
            foreach (var name in key?.GetValueNames() ?? [])
                if (key!.GetValue(name) is string command && command.Length > 0)
                    yield return Create(source, name, command, IsApproved(source, name));
        }
    }

    /// <summary>Dónde anota Windows si un arranque está apagado. Es el mismo lugar que usa el Administrador de tareas.</summary>
    internal static (RegistryKey Root, string Path)? ApprovedPlace(StartSource source) => source switch
    {
        StartSource.RunUser => (Registry.CurrentUser, ApprovedPath + "Run"),
        StartSource.RunMachine => (Reg.Machine, ApprovedPath + "Run"),
        StartSource.RunMachine32 => (Reg.Machine, ApprovedPath + "Run32"),
        StartSource.StartupUser => (Registry.CurrentUser, ApprovedPath + "StartupFolder"),
        StartSource.StartupMachine => (Reg.Machine, ApprovedPath + "StartupFolder"),
        _ => null,
    };

    internal static bool IsApproved(StartSource source, string name) =>
        ApprovedPlace(source) is not { } place
        || Reg.Value(place.Root, place.Path, name) is not byte[] { Length: > 0 } state
        || state[0] % 2 == 0;

    private static IEnumerable<Autorun> StartupFolders()
    {
        foreach (var (folder, source) in new[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartSource.StartupUser),
            (Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), StartSource.StartupMachine),
        })
        {
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.EnumerateFiles(folder).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                yield return Create(source, Path.GetFileName(file), file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Target(file) : $"\"{file}\"",
                    IsApproved(source, Path.GetFileName(file)));
        }
    }

    private static string Target(string shortcut)
    {
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = shell.CreateShortcut(shortcut);
            string target = link.TargetPath, arguments = link.Arguments;
            return target.Length == 0 ? $"\"{shortcut}\"" : $"\"{target}\" {arguments}".Trim();
        }
        catch (COMException) { return $"\"{shortcut}\""; }
    }

    private static IEnumerable<Autorun> Services()
    {
        const string path = @"SYSTEM\CurrentControlSet\Services";
        using var list = Reg.Open(Reg.Machine, path);
        foreach (var name in list?.GetSubKeyNames() ?? [])
        {
            using var key = Reg.Open(list!, name);
            // Solo servicios (no controladores) que arrancan solos.
            if (key?.GetValue("Type") is not int type || (type & 0x30) == 0 || key.GetValue("Start") is not 2) continue;
            if (key.GetValue("ImagePath") is not string command || command.Length == 0) continue;
            var item = Create(StartSource.Service, name, command, true);
            if (item.Program.FileName.Equals("svchost.exe", StringComparison.OrdinalIgnoreCase)
                && Reg.Value(Reg.Machine, $@"{path}\{name}\Parameters", "ServiceDll") is string library)
                item = item with { Program = Signatures.Describe(CommandLine.Parse(library).Program), Command = $"{command} [{library}]" };
            yield return item;
        }
    }

    private static List<Autorun> Tasks()
    {
        var found = new List<Autorun>();
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        Walk(service.GetFolder("\\"));
        return found;

        void Walk(dynamic folder)
        {
            foreach (dynamic task in folder.GetTasks(1))
            {
                try
                {
                    string path = task.Path;
                    bool enabled = task.Enabled;
                    var xml = XDocument.Parse((string)task.Xml);
                    var names = xml.Root!.Name.Namespace;
                    foreach (var exec in xml.Descendants(names + "Exec"))
                    {
                        var command = $"\"{exec.Element(names + "Command")?.Value.Trim().Trim('"')}\" {exec.Element(names + "Arguments")?.Value}".Trim();
                        found.Add(Create(StartSource.Task, path, command, enabled));
                    }
                }
                catch (Exception e) when (e is COMException or UnauthorizedAccessException or System.Xml.XmlException or FileNotFoundException) { }
            }
            foreach (dynamic child in folder.GetFolders(0)) Walk(child);
        }
    }

    internal static Autorun Create(StartSource source, string name, string command, bool enabled)
    {
        var (program, arguments) = CommandLine.Parse(command);
        return new Autorun(source, name, command, arguments, Signatures.Describe(program), enabled);
    }

    public static IReadOnlyList<OddStart> Odd() => [.. Wmi(), .. Debuggers(), .. Winlogon()];

    private static List<OddStart> Wmi()
    {
        var found = new List<OddStart>();
        foreach (var (type, field) in new[] { ("CommandLineEventConsumer", "CommandLineTemplate"), ("ActiveScriptEventConsumer", "ScriptText") })
        {
            using var search = new ManagementObjectSearcher(@"root\subscription", $"SELECT * FROM {type}");
            foreach (var item in search.Get())
                using (item) found.Add(new OddStart(OddKind.Wmi, item["Name"] as string ?? type, item[field] as string ?? ""));
        }
        return found;
    }

    private static IEnumerable<OddStart> Debuggers()
    {
        const string path = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";
        using var list = Reg.Open(Reg.Machine, path);
        foreach (var name in list?.GetSubKeyNames() ?? [])
        {
            using var key = Reg.Open(list!, name);
            if (key?.GetValue("Debugger") is string command && command.Length > 0) yield return new OddStart(OddKind.Debugger, name, command);
        }
    }

    private static IEnumerable<OddStart> Winlogon()
    {
        const string path = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon";
        var shell = Reg.String(Reg.Machine, path, "Shell").Trim();
        if (shell.Length > 0 && !shell.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)) yield return new OddStart(OddKind.Winlogon, "Shell", shell);
        var userShell = Reg.String(Reg.User, path, "Shell").Trim();
        if (userShell.Length > 0 && !userShell.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)) yield return new OddStart(OddKind.Winlogon, "Shell (user)", userShell);
        var init = Reg.String(Reg.Machine, path, "Userinit").Trim().TrimEnd(',');
        if (init.Length > 0 && !CommandLine.Parse(init).Program.Equals(Path.Combine(Environment.SystemDirectory, "userinit.exe"), StringComparison.OrdinalIgnoreCase))
            yield return new OddStart(OddKind.Winlogon, "Userinit", init);

        const string windows = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Windows";
        var libraries = Reg.String(Reg.Machine, windows, "AppInit_DLLs").Trim();
        if (libraries.Length > 0 && Reg.Number(Reg.Machine, windows, "LoadAppInit_DLLs") == 1) yield return new OddStart(OddKind.AppInit, "AppInit_DLLs", libraries);
    }

    /// <summary>Archivos que se hacen pasar por documentos, en los lugares donde suelen caer.</summary>
    public static IReadOnlyList<DisguisedFile> Disguised() => Disguised(
        [KnownFolders.Downloads, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.GetTempPath()]);

    internal static IReadOnlyList<DisguisedFile> Disguised(IEnumerable<string> folders)
    {
        var options = new System.IO.EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, MaxRecursionDepth = 2 };
        return [.. folders.Where(Directory.Exists).SelectMany(f => Directory.EnumerateFiles(f, "*", options))
            .Select(f => (Path: f, Looks: Rules.HiddenRules.LooksLike(Path.GetFileName(f))))
            .Where(f => f.Looks is not null).Select(f => new DisguisedFile(f.Path, f.Looks!))];
    }
}
