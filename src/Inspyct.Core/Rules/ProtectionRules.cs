namespace Inspyct.Core.Rules;

/// <summary>¿Está protegida?</summary>
public static class ProtectionRules
{
    public static readonly int[] FirewallProfiles = [1, 2, 4];

    public static IEnumerable<Finding> Antivirus(IReadOnlyList<AntivirusProduct> products, DefenderState? defender, DateTime now)
    {
        var active = products.FirstOrDefault(p => p is { Active: true, IsDefender: false }) ?? products.FirstOrDefault(p => p.Active);
        if (active is null)
        {
            yield return Bad("protection.antivirus.off");
            yield break;
        }
        if (active.IsDefender && defender is { RealTime: false }) yield return Bad("protection.antivirus.realtime");
        var old = active.IsDefender && defender?.SignaturesUpdated is { } updated ? now - updated > TimeSpan.FromDays(7) : !active.UpToDate;
        if (old) yield return Bad("protection.antivirus.old", active.Name);
        else if (!active.IsDefender || defender is not { RealTime: false })
            yield return Make.Good("protection.antivirus", Area.Protection, "protection.antivirus.good", active.Name);

        static Finding Bad(string key, params object[] args) => Make.One("protection.antivirus", Area.Protection, Status.Fix, key, args) with
        {
            Fingerprint = key,
            Open = OpenTarget.WindowsSecurity,
            Steps = [new("step.antivirus.open")],
        };
    }

    // Ignorar uno de estos tipos es dejar pasar casi cualquier virus.
    private static readonly HashSet<string> ProgramExtensions = ["exe", "dll", "scr", "com", "bat", "cmd", "ps1", "js", "vbs", "hta", "msi"];

    public static IEnumerable<Finding> Exclusions(AdminData? admin)
    {
        if (admin is null)
        {
            yield return Make.NeedsAdmin("protection.exclusions", Area.Protection, "protection.exclusions.unknown");
            yield break;
        }
        if (admin.Exclusions.Count == 0) yield return Make.Good("protection.exclusions", Area.Protection, "protection.exclusions.none");
        foreach (var (property, path) in admin.Exclusions)
        {
            var wide = property switch
            {
                "ExclusionExtension" => ProgramExtensions.Contains(path.TrimStart('.', '*').ToLowerInvariant()),
                "ExclusionProcess" => RiskyPlaces.Contains(path),
                _ => path.TrimEnd('\\', '*').Length <= 2 || RiskyPlaces.Contains(path.TrimEnd('\\') + "\\"),
            };
            yield return Make.One($"protection.exclusions.{path}", Area.Protection, wide ? Status.Fix : Status.Look,
                wide ? "protection.exclusions.wide" : "protection.exclusions.some", path) with
            {
                Fingerprint = path,
                Fix = new FixRequest(FixKind.Exclusion, path, property),
                Steps = [new("step.exclusions.recognize")],
            };
        }
    }

    public static IEnumerable<Finding> Threats(IReadOnlyList<Threat> threats)
    {
        foreach (var threat in threats.Where(t => t.Active))
            yield return Make.One($"protection.threat.{threat.Id}", Area.Protection, Status.Fix, "protection.threat.active", threat.Name) with
            {
                Details = threat.Files,
                Steps = [new("step.threat.remove"), new("step.scan.offline")],
            };
        var past = threats.Where(t => !t.Active).ToList();
        if (threats.All(t => !t.Active))
            yield return Make.Good("protection.threat", Area.Protection, past.Count == 0 ? "protection.threat.none" : "protection.threat.past", past.Count) with
            {
                Details = [.. past.OrderByDescending(t => t.When).Select(t => $"{t.When:yyyy-MM-dd}  {t.Name}")],
            };
    }

    public static IEnumerable<Finding> Firewall(IReadOnlyDictionary<int, bool> enabled, IReadOnlyList<string> otherFirewalls)
    {
        if (otherFirewalls.Count > 0)
        {
            yield return Make.Good("protection.firewall", Area.Protection, "protection.firewall.other", otherFirewalls[0]);
            yield break;
        }
        var off = FirewallProfiles.Where(p => enabled.TryGetValue(p, out var on) && !on).ToList();
        foreach (var profile in off)
            yield return Make.One($"protection.firewall.{profile}", Area.Protection, Status.Fix, "protection.firewall.off", new Text($"firewall.profile.{profile}")) with
            {
                Fix = new FixRequest(FixKind.Firewall, $"{profile}"),
                Open = OpenTarget.WindowsSecurity,
            };
        if (off.Count == 0) yield return Make.Good("protection.firewall", Area.Protection, "protection.firewall.good");
    }

    // Fin de las actualizaciones para Home y Pro, por número de compilación (consultado el 26/12/2026).
    private static readonly (int Build, string Name, DateTime Ends)[] Releases =
    [
        (19045, "Windows 10 22H2", new(2025, 10, 14)),
        (22000, "Windows 11 21H2", new(2023, 10, 10)),
        (22621, "Windows 11 22H2", new(2024, 10, 8)),
        (22631, "Windows 11 23H2", new(2025, 11, 11)),
        (26100, "Windows 11 24H2", new(2026, 10, 13)),
        (26200, "Windows 11 25H2", new(2027, 10, 12)),
        (26300, "Windows 11 26H2", new(2028, 10, 10)),
        (28000, "Windows 11 26H1", new(2028, 3, 14)),
    ];

    public static IEnumerable<Finding> Windows(WindowsVersion version, DateTime? lastUpdate, DateTime now)
    {
        var release = Releases.FirstOrDefault(r => r.Build == version.Build);
        if (version.Build < Releases[0].Build || (release.Build != 0 && release.Ends < now && !version.LongSupport))
            yield return Make.One("protection.windows", Area.Protection, Status.Fix, "protection.windows.old", version.Name) with
            {
                Open = OpenTarget.WindowsUpdate,
                Steps = [new("step.windows.upgrade")],
            };
        else if (release.Build == 0 || version.LongSupport)
            yield return Make.One("protection.windows", Area.Protection, Status.Unknown, "protection.windows.unknown", version.Name, version.Build) with { Open = OpenTarget.WindowsUpdate };
        else
            yield return Make.Good("protection.windows", Area.Protection, "protection.windows.good", version.Name, release.Ends);

        if (lastUpdate is null)
            yield return Make.One("protection.updates", Area.Protection, Status.Unknown, "protection.updates.unknown") with { Open = OpenTarget.WindowsUpdate };
        else if (now - lastUpdate > TimeSpan.FromDays(45))
            yield return Make.One("protection.updates", Area.Protection, Status.Look, "protection.updates.old", lastUpdate.Value.Date) with
            {
                Fingerprint = $"{lastUpdate:O}",
                Open = OpenTarget.WindowsUpdate,
                Steps = [new("step.windows.update")],
            };
        else
            yield return Make.Good("protection.updates", Area.Protection, "protection.updates.good", lastUpdate.Value.Date);
    }

    public static IEnumerable<Finding> Hardening(HardeningState state)
    {
        yield return state switch
        {
            { UacEnabled: false } => Bad("protection.uac", Status.Fix, "protection.uac.off", OpenTarget.UserAccountControl),
            { UacPrompts: false } => Bad("protection.uac", Status.Look, "protection.uac.silent", OpenTarget.UserAccountControl),
            _ => Make.Good("protection.uac", Area.Protection, "protection.uac.good"),
        };
        yield return state.SmartScreen
            ? Make.Good("protection.smartscreen", Area.Protection, "protection.smartscreen.good")
            : Bad("protection.smartscreen", Status.Look, "protection.smartscreen.off", OpenTarget.WindowsSecurity);
        yield return state.SecureBoot switch
        {
            true => Make.Good("protection.secureboot", Area.Protection, "protection.secureboot.good"),
            false => Bad("protection.secureboot", Status.Look, "protection.secureboot.off", null),
            null => Make.One("protection.secureboot", Area.Protection, Status.Unknown, "protection.secureboot.unknown"),
        };
        yield return state.DiskEncrypted switch
        {
            true => Make.Good("protection.encryption", Area.Protection, "protection.encryption.good"),
            false => Bad("protection.encryption", Status.Look, "protection.encryption.off", OpenTarget.Encryption),
            null => Make.One("protection.encryption", Area.Protection, Status.Unknown, "protection.encryption.unknown"),
        };

        static Finding Bad(string id, Status status, string key, OpenTarget? open) =>
            Make.One(id, Area.Protection, status, key) with { Fingerprint = key, Open = open };
    }
}
