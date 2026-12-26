using System.Text.RegularExpressions;

namespace Inspyct.Core.Rules;

/// <summary>¿Hay algo escondido?</summary>
public static partial class HiddenRules
{
    // Programas de Windows que ejecutan lo que otro les pase: la firma de ellos no dice nada del contenido.
    private static readonly HashSet<string> Interpreters = new(StringComparer.OrdinalIgnoreCase)
    {
        "powershell.exe", "pwsh.exe", "cmd.exe", "wscript.exe", "cscript.exe", "mshta.exe", "rundll32.exe", "regsvr32.exe",
    };

    [GeneratedRegex(@"(^|\s)[-/]e(nc|ncodedcommand|c)?\s+[A-Za-z0-9+/=]{16,}|downloadstring|downloadfile|frombase64|\biex\b|invoke-expression|javascript:|vbscript:|https?://", RegexOptions.IgnoreCase)]
    private static partial Regex Hostile();

    [GeneratedRegex(@"[A-Za-z]:\\[^""|<>*?]+?\.(ps1|bat|cmd|vbs|vbe|js|jse|wsf|hta|dll|ocx)", RegexOptions.IgnoreCase)]
    private static partial Regex ScriptPath();

    internal enum Verdict { Trusted, Doubtful, Dangerous }

    internal static Verdict Judge(Program program, string arguments)
    {
        if (program.Signature.IsDoubtful) return RiskyPlaces.Contains(program.Path) ? Verdict.Dangerous : Verdict.Doubtful;
        if (Interpreters.Contains(program.FileName))
        {
            if (Hostile().IsMatch(arguments)) return Verdict.Dangerous;
            if (ScriptPath().Matches(arguments).Any(m => RiskyPlaces.Contains(m.Value))) return Verdict.Dangerous;
        }
        return Verdict.Trusted;
    }

    public static IEnumerable<Finding> Autoruns(IReadOnlyList<Autorun> autoruns)
    {
        var enabled = autoruns.Where(a => a.Enabled).ToList();
        var trusted = new List<Autorun>();
        foreach (var item in enabled)
        {
            var verdict = Judge(item.Program, item.Arguments);
            if (verdict == Verdict.Trusted) { trusted.Add(item); continue; }
            var dangerous = verdict == Verdict.Dangerous;
            var key = dangerous ? "hidden.autorun.danger" : "hidden.autorun.unsigned";
            yield return Make.One($"hidden.autorun.{item.Source}.{item.Name}", Area.Hidden, dangerous ? Status.Fix : Status.Look, key,
                item.Name[(item.Source == StartSource.Task ? item.Name.LastIndexOf('\\') + 1 : 0)..]) with
            {
                Details = Make.Lines(item.Command, $"{item.Source}: {item.Name}"),
                Fingerprint = item.Command + item.Program.Stamp,
                Fix = FixFor(item),
                Open = OpenTarget.FileLocation,
                OpenArgument = item.Program.Path,
                ScanPath = item.Program.Signature.State == SignatureState.Missing ? null : item.Program.Path,
                Steps = [new("step.autorun.recognize"), new("step.scan")],
            };
        }
        yield return Make.Good("hidden.autorun", Area.Hidden, "hidden.autorun.good", trusted.Count) with
        {
            Details = [.. trusted.OrderBy(a => a.Source).ThenBy(a => a.Name).Select(a => $"{a.Source}  {a.Name}  {a.Program.Signature.Signer}".TrimEnd())],
        };
    }

    private static FixRequest? FixFor(Autorun item) => item.Source switch
    {
        StartSource.RunOnce => null,
        StartSource.Service => new FixRequest(FixKind.Service, item.Name),
        StartSource.Task => new FixRequest(FixKind.ScheduledTask, item.Name),
        _ => new FixRequest(FixKind.StartupItem, item.Source.ToString(), item.Name),
    };

    public static IEnumerable<Finding> Unusual(IReadOnlyList<OddStart> odd)
    {
        if (odd.Count == 0) yield return Make.Good("hidden.odd", Area.Hidden, "hidden.odd.none");
        foreach (var item in odd)
            yield return Make.One($"hidden.odd.{item.Kind}.{item.Name}", Area.Hidden, Status.Fix, "hidden.odd.found", item.Name) with
            {
                Details = Make.Lines($"{item.Kind}: {item.Name}", item.Command),
                Fingerprint = item.Command,
                Steps = [new("step.odd.recognize"), new("step.scan.full"), new("step.expert")],
            };
    }

    public static IEnumerable<Finding> Running(IReadOnlyList<RunningProgram> running)
    {
        var doubtful = running.Where(r => r.Program.Signature.IsDoubtful && RiskyPlaces.Contains(r.Program.Path))
            .DistinctBy(r => r.Program.Path, StringComparer.OrdinalIgnoreCase).ToList();
        if (doubtful.Count == 0) yield return Make.Good("hidden.running", Area.Hidden, "hidden.running.none", running.Count);
        foreach (var item in doubtful)
            yield return Make.One($"hidden.running.{item.Program.Path}", Area.Hidden, Status.Look, "hidden.running.found", item.Program.FileName) with
            {
                Details = [item.Program.Path, $"PID {item.Pid}"],
                Fingerprint = item.Program.Stamp,
                Open = OpenTarget.FileLocation,
                OpenArgument = item.Program.Path,
                ScanPath = item.Program.Path,
                Steps = [new("step.running.recognize"), new("step.scan")],
            };
    }

    private const string Bait = "pdf|docx?|xlsx?|pptx?|jpe?g|png|gif|mp4|avi|mp3|txt|zip|rar";
    private const string Runs = "exe|scr|com|pif|bat|cmd|js|jse|vbs|vbe|wsf|hta";

    [GeneratedRegex($@"\.({Bait})\s*\.({Runs})$", RegexOptions.IgnoreCase)]
    private static partial Regex DoubleExtension();

    /// <summary>"factura.pdf.exe" parece un PDF pero es un programa. También el truco de invertir el texto.</summary>
    public static string? LooksLike(string fileName)
    {
        if (fileName.Contains('\u202E')) return "?";
        var match = DoubleExtension().Match(fileName);
        return match.Success ? match.Groups[1].Value.ToUpperInvariant() : null;
    }

    public static IEnumerable<Finding> Disguised(IReadOnlyList<DisguisedFile> files)
    {
        if (files.Count == 0) yield return Make.Good("hidden.disguised", Area.Hidden, "hidden.disguised.none");
        foreach (var file in files.Take(20))
            yield return Make.One($"hidden.disguised.{file.Path}", Area.Hidden, Status.Fix, "hidden.disguised.found",
                Path.GetFileName(file.Path), file.LooksLike) with
            {
                Details = [file.Path],
                Fingerprint = file.Path,
                Open = OpenTarget.FileLocation,
                OpenArgument = file.Path,
                ScanPath = file.Path,
                Steps = [new("step.disguised.dontopen"), new("step.scan"), new("step.disguised.delete")],
            };
    }

    public static IEnumerable<Finding> RecentInstalls(IReadOnlyList<InstalledApp> apps, DateTime now)
    {
        var recent = apps.Where(a => a.InstalledOn is { } d && now - d < TimeSpan.FromDays(30)).OrderByDescending(a => a.InstalledOn).ToList();
        yield return Make.Good("hidden.installs", Area.Hidden, recent.Count == 0 ? "hidden.installs.none" : "hidden.installs.some", recent.Count) with
        {
            Details = [.. recent.Select(a => $"{a.InstalledOn:yyyy-MM-dd}  {a.Name}  {a.Publisher}".TrimEnd())],
            Open = OpenTarget.Apps,
        };
    }
}
