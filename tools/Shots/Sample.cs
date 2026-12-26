using System.IO;
using Inspyct.App.Pages;
using Inspyct.Core;
using Inspyct.Core.Rules;

namespace Shots;

/// <summary>Una computadora inventada, con un poco de todo.</summary>
internal static class Sample
{
    private static readonly DateTime Now = DateTime.Today.AddHours(18).AddMinutes(20);
    private static readonly Signature Known = new(SignatureState.Signed, "Contoso"), None = new(SignatureState.Unsigned);
    private static Inspyct.Core.Program P(string path, Signature signature) => new(path, signature);

    public static Report Report()
    {
        var session = new RemoteSession("TeamViewer", Now.AddDays(-9).AddHours(-3), Now.AddDays(-9).AddHours(-2), "PC-SOPORTE (123456789)");
        AdminData admin = new([], Now.AddDays(-31), [], [new("ExclusionPath", @"D:\Juegos")]);
        BrowserData browser = new(["Chrome", "Edge"],
            [new("Chrome", "Default", "aaaa", "Bloqueador", true, ExtensionOrigin.Store, true), new("Chrome", "Default", "bbbb", "Cupones Ya", true, ExtensionOrigin.Folder, true), new("Edge", "Default", "cccc", "Notas", true, ExtensionOrigin.Store, false)],
            [new("Chrome", "Default", SitePermissionKind.Notifications, "premios.example"), new("Chrome", "Default", SitePermissionKind.Camera, "reunion.example")], [], []);
        (string Check, IEnumerable<Finding> Findings)[] all =
        [
            ("remote-tools", RemoteRules.Tools([new("teamviewer", "TeamViewer", true, true, @"C:\Program Files\TeamViewer\TeamViewer.exe", @"C:\Program Files\TeamViewer\Connections_incoming.txt", [session])])),
            ("remote-sessions", RemoteRules.Sessions([new("teamviewer", "TeamViewer", true, true, null, @"C:\Program Files\TeamViewer\Connections_incoming.txt", [session])])),
            ("remote-desktop", RemoteRules.RemoteDesktop(new(false, true, []))),
            ("remote-assistance", RemoteRules.RemoteAssistance(true)),
            ("remote-services", RemoteRules.RemoteServices([])),
            ("sign-ins", RemoteRules.SignIns(null)),
            ("users", RemoteRules.Users([new("ana", true, true, false), new("Invitado", false, false, true)], null, Now)),
            ("shares", RemoteRules.Shares([])),
            ("camera", PrivacyRules.Uses(DeviceKind.Camera, [new(DeviceKind.Camera, "Zoom", P(@"C:\Zoom.exe", Known), Now.AddDays(-1), Now.AddDays(-1))])),
            ("microphone", PrivacyRules.Uses(DeviceKind.Microphone, [new(DeviceKind.Microphone, "Grabador", P(@"C:\Grabador\grabador.exe", None), Now.AddDays(-4), Now.AddDays(-4))])),
            ("location", PrivacyRules.Uses(DeviceKind.Location, [])),
            ("site-permissions", PrivacyRules.Sites(browser)),
            ("autoruns", HiddenRules.Autoruns([
                new(StartSource.RunUser, "Actualizador", @"C:\Users\ana\AppData\Local\Temp\upd.exe", "", P(Path.Combine(Path.GetTempPath(), "upd.exe"), None), true),
                new(StartSource.RunUser, "Lanzador de juegos", @"C:\Juegos\lanzador.exe", "", P(@"C:\Juegos\lanzador.exe", None), true),
                new(StartSource.RunUser, "OneDrive", @"C:\OneDrive.exe", "", P(@"C:\OneDrive.exe", Known), true)])),
            ("odd-starts", HiddenRules.Unusual([])),
            ("running", HiddenRules.Running([new(1, P(@"C:\a.exe", Known))])),
            ("disguised", HiddenRules.Disguised([])),
            ("installs", HiddenRules.RecentInstalls([new("Zoom", "", "", Now.AddDays(-6), "")], Now)),
            ("extensions", BrowserRules.Extensions(browser)),
            ("notifications", BrowserRules.Notifications(browser)),
            ("browser-policies", BrowserRules.Policies(browser)),
            ("proxy", NetworkRules.Proxy(new(false, "", ""))),
            ("dns", NetworkRules.Dns(["192.168.0.1"])),
            ("hosts", NetworkRules.Hosts([])),
            ("wifi", NetworkRules.Wifi(WifiSecurity.Good)),
            ("antivirus", ProtectionRules.Antivirus([new("Windows Defender", true, true, true)], Defender, Now)),
            ("exclusions", ProtectionRules.Exclusions(admin)),
            ("threats", ProtectionRules.Threats([])),
            ("firewall", ProtectionRules.Firewall(ProtectionRules.FirewallProfiles.ToDictionary(p => p, _ => true), [])),
            ("windows", ProtectionRules.Windows(new("Windows 11 25H2", 26200, false), Now.AddDays(-12), Now)),
            ("hardening", ProtectionRules.Hardening(new(true, true, true, true, false))),
        ];
        TimelineEvent[] timeline =
        [
            new(Now.AddHours(-9), TimelineKind.Power, new Text("timeline.power.start"), ""),
            new(Now.AddDays(-1), TimelineKind.Camera, new Text("timeline.camera", "Zoom"), ""),
            new(Now.AddDays(-4), TimelineKind.Microphone, new Text("timeline.microphone", "Grabador"), ""),
            new(Now.AddDays(-6).Date, TimelineKind.Installed, new Text("timeline.installed", "Zoom"), "Zoom Video Communications") { DateOnly = true },
            new(session.Start, TimelineKind.Remote, new Text("timeline.remote.minutes", "TeamViewer", 60), session.Who),
            new(session.Start.AddHours(-1), TimelineKind.Power, new Text("timeline.power.crash"), ""),
        ];
        return new Report(Now, TimeSpan.FromSeconds(9), [.. all.SelectMany(a => a.Findings.Select(f => f with { Check = a.Check }))], timeline, new Dictionary<TimelineKind, DateTime> { [TimelineKind.Power] = Now.AddDays(-60) });
    }

    private static DefenderState Defender => new(true, true, Now.AddHours(-7), Now.AddDays(-2), TimeSpan.FromSeconds(74), null, null);

    public static AntivirusView Antivirus() => new(new("Windows Defender", true, true, true), Defender,
        [new(1, "Trojan:Win32/Ejemplo", 5, false, [@"C:\Users\ana\Downloads\factura.exe"], Now.AddDays(-20))]);

    public static IReadOnlyList<Change> Changes() =>
    [
        new("1", Now, new(FixKind.StartupItem, nameof(StartSource.RunUser), "Actualizador"), "", "hidden.autorun.danger.t", ["Actualizador"], "autoruns"),
        new("2", Now.AddDays(-1), new(FixKind.RemoteAssistance), "", "remote.assistance.on.t", [], "remote-assistance") { Undone = true },
    ];
}
