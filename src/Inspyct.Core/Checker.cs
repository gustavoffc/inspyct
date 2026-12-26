using System.Diagnostics;
using Inspyct.Core.Rules;
using Inspyct.Core.Windows;

namespace Inspyct.Core;

/// <summary>Un chequeo: lee lo que necesita y aplica su regla.</summary>
public sealed record CheckSpec(string Id, Area Area, Func<Scan, IEnumerable<Finding>> Run);

/// <summary>Lo leído en una revisión. Cada dato se lee una sola vez aunque lo usen varios chequeos.</summary>
public sealed class Scan(AdminData? admin, DateTime now)
{
    public AdminData? Admin { get; } = admin;
    public DateTime Now { get; } = now;

    private readonly Lazy<IReadOnlyList<InstalledApp>> _apps = new(Programs.Installed);
    private readonly Lazy<IReadOnlyList<DeviceUse>> _uses = new(Privacy.Uses);
    private readonly Lazy<BrowserData> _browsers = new(Browsers.Read);
    private readonly Lazy<IReadOnlyList<Endpoint>> _endpoints = new(Network.Endpoints);
    private readonly Lazy<RemoteDesktopState> _remoteDesktop = new(RemoteAccess.RemoteDesktop);
    private readonly Lazy<IReadOnlyList<Threat>> _threats = new(() => AntivirusProbe.DefenderInUse ? Antivirus.Threats() : []);
    private Lazy<IReadOnlyList<RemoteTool>>? _tools;

    public IReadOnlyList<InstalledApp> Apps => _apps.Value;
    public IReadOnlyList<DeviceUse> Uses => _uses.Value;
    public BrowserData Browser => _browsers.Value;
    public IReadOnlyList<Endpoint> Endpoints => _endpoints.Value;
    public RemoteDesktopState RemoteDesktop => _remoteDesktop.Value;
    public IReadOnlyList<Threat> Threats => _threats.Value;
    public IReadOnlyList<RemoteTool> Tools => LazyInitializer.EnsureInitialized(ref _tools, () => new(() => RemoteAccess.Tools(Apps))).Value;
}

internal static class AntivirusProbe
{
    public static bool DefenderInUse => Protection.AntivirusProducts().Any(p => p is { IsDefender: true, Active: true });
}

public static class Checker
{
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    public static readonly IReadOnlyList<CheckSpec> All =
    [
        new("remote-tools", Area.Access, s => RemoteRules.Tools(s.Tools)),
        new("remote-sessions", Area.Access, s => RemoteRules.Sessions(s.Tools)),
        new("remote-desktop", Area.Access, s => RemoteRules.RemoteDesktop(s.RemoteDesktop)),
        new("remote-assistance", Area.Access, _ => RemoteRules.RemoteAssistance(RemoteAccess.RemoteAssistance())),
        new("remote-services", Area.Access, _ => RemoteRules.RemoteServices(RemoteAccess.RemoteServices())),
        new("sign-ins", Area.Access, s => RemoteRules.SignIns(s.Admin)),
        new("users", Area.Access, s => RemoteRules.Users(Accounts.Users(), s.Admin, s.Now)),
        new("shares", Area.Access, _ => RemoteRules.Shares(Accounts.Shares())),

        new("camera", Area.Privacy, s => PrivacyRules.Uses(DeviceKind.Camera, s.Uses)),
        new("microphone", Area.Privacy, s => PrivacyRules.Uses(DeviceKind.Microphone, s.Uses)),
        new("location", Area.Privacy, s => PrivacyRules.Uses(DeviceKind.Location, s.Uses)),
        new("site-permissions", Area.Privacy, s => PrivacyRules.Sites(s.Browser)),

        new("autoruns", Area.Hidden, _ => HiddenRules.Autoruns(Autoruns.Read())),
        new("odd-starts", Area.Hidden, _ => HiddenRules.Unusual(Autoruns.Odd())),
        new("running", Area.Hidden, _ => HiddenRules.Running(Programs.Running())),
        new("disguised", Area.Hidden, _ => HiddenRules.Disguised(Autoruns.Disguised())),
        new("installs", Area.Hidden, s => HiddenRules.RecentInstalls(s.Apps, s.Now)),

        new("extensions", Area.Browser, s => BrowserRules.Extensions(s.Browser)),
        new("notifications", Area.Browser, s => BrowserRules.Notifications(s.Browser)),
        new("browser-policies", Area.Browser, s => BrowserRules.Policies(s.Browser)),

        new("ports", Area.Network, s => NetworkRules.Ports(s.Endpoints)),
        new("connections", Area.Network, s => NetworkRules.Connections(s.Endpoints)),
        new("proxy", Area.Network, _ => NetworkRules.Proxy(Network.Proxy())),
        new("dns", Area.Network, _ => NetworkRules.Dns(Network.DnsServers())),
        new("hosts", Area.Network, _ => NetworkRules.Hosts(Network.Hosts())),
        new("firewall-rules", Area.Network, _ => NetworkRules.FirewallRules(Network.FirewallRules())),
        new("wifi", Area.Network, _ => NetworkRules.Wifi(Network.Wifi())),

        new("antivirus", Area.Protection, s =>
        {
            var products = Protection.AntivirusProducts();
            return ProtectionRules.Antivirus(products, products.Any(p => p is { IsDefender: true, Active: true }) ? Antivirus.State() : null, s.Now);
        }),
        new("exclusions", Area.Protection, s => ProtectionRules.Exclusions(s.Admin)),
        new("threats", Area.Protection, s => ProtectionRules.Threats(s.Threats)),
        new("firewall", Area.Protection, _ => ProtectionRules.Firewall(Network.FirewallProfiles(), Protection.OtherFirewalls())),
        new("windows", Area.Protection, s => ProtectionRules.Windows(Protection.Version(), Protection.LastUpdate(), s.Now)),
        new("hardening", Area.Protection, _ => ProtectionRules.Hardening(Protection.Hardening())),
    ];

    public static async Task<Report> RunAsync(AdminData? admin, IProgress<(int Done, int Total)>? progress = null, IReadOnlyList<CheckSpec>? checks = null, TimeSpan? limit = null)
    {
        checks ??= All;
        var clock = Stopwatch.StartNew();
        var scan = new Scan(admin, DateTime.Now);
        var done = 0;
        var timeline = Task.Run(() => TimelineReader.Read(scan));
        var results = await Task.WhenAll(checks.Select(async check =>
        {
            var findings = await RunOneAsync(check, scan, limit ?? Limit);
            progress?.Report((Interlocked.Increment(ref done), checks.Count));
            return findings;
        }));
        var (events, since) = await timeline;
        return new Report(scan.Now, clock.Elapsed, [.. results.SelectMany(r => r)], events, since);
    }

    /// <summary>Repite un solo chequeo, para mostrar el resultado real después de un arreglo.</summary>
    public static Task<IReadOnlyList<Finding>> RepeatAsync(string id, AdminData? admin) =>
        RunOneAsync(All.First(c => c.Id == id), new Scan(admin, DateTime.Now), Limit);

    /// <summary>El que falla o tarda demasiado queda gris, con el motivo, y no frena a los demás.</summary>
    private static async Task<IReadOnlyList<Finding>> RunOneAsync(CheckSpec check, Scan scan, TimeSpan limit)
    {
        // Hilo propio: si queda colgado no le quita lugar a los otros chequeos.
        var work = Task.Factory.StartNew(() => check.Run(scan).Select(f => f with { Check = check.Id }).ToList(),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try { return await work.WaitAsync(limit); }
        catch (TimeoutException) { return [Failed("check.timeout", $"{limit.TotalSeconds:0} s")]; }
        catch (Exception e) { return [Failed("check.failed", $"{e.GetType().Name}: {e.Message}")]; }

        Finding Failed(string key, string reason) =>
            Make.One($"failed.{check.Id}", check.Area, Status.Unknown, key, new Text($"check.{check.Id}")) with { Check = check.Id, Details = [reason] };
    }
}

/// <summary>Junta en orden todo lo que tiene fecha.</summary>
public static class TimelineReader
{
    public static (IReadOnlyList<TimelineEvent> Events, IReadOnlyDictionary<TimelineKind, DateTime> Since) Read(Scan scan)
    {
        var events = new List<TimelineEvent>();
        var since = new Dictionary<TimelineKind, DateTime>();

        // Si una fuente falla, las demás igual aparecen.
        void Add(Func<IEnumerable<TimelineEvent>> source)
        {
            try { events.AddRange(source()); }
            catch (Exception e) { Debug.WriteLine(e); }
        }

        Add(() => scan.Tools.SelectMany(t => t.Sessions).Concat(scan.RemoteDesktop.Sessions).Select(s =>
            new TimelineEvent(s.Start, TimelineKind.Remote, s.End is { } end && end > s.Start
                ? new Text("timeline.remote.minutes", s.Tool, Math.Max(1, (int)Math.Round((end - s.Start).TotalMinutes)))
                : new Text("timeline.remote", s.Tool), s.Who)));
        Add(() => scan.Uses.Where(u => u.Device != DeviceKind.Location).Select(u => new TimelineEvent(u.Start,
            u.Device == DeviceKind.Camera ? TimelineKind.Camera : TimelineKind.Microphone,
            new Text(u.Device == DeviceKind.Camera ? "timeline.camera" : "timeline.microphone", u.App), u.Program?.Path ?? "")));
        Add(() => scan.Apps.Where(a => a.InstalledOn is not null).Select(a =>
            new TimelineEvent(a.InstalledOn!.Value, TimelineKind.Installed, new Text("timeline.installed", a.Name), a.Publisher, true)));
        Add(() => scan.Threats.Where(t => t.When is not null).Select(t => new TimelineEvent(t.When!.Value, TimelineKind.Threat, new Text("timeline.threat", t.Name), string.Join(", ", t.Files))));
        Add(Events.Power);
        Add(() => scan.Admin?.SignIns.Where(s => s.RemoteDesktop || !s.Success).Select(s =>
            new TimelineEvent(s.When, TimelineKind.SignIn, new Text(s.Success ? "timeline.signin" : "timeline.signin.failed", s.User), s.From)) ?? []);
        Add(() => scan.Admin?.UsersCreated.Select(u => new TimelineEvent(u.When, TimelineKind.User, new Text("timeline.user", u.Name), u.By)) ?? []);

        if (Events.Oldest("System") is { } system) since[TimelineKind.Power] = system;
        if (Events.OldestRemoteDesktop() is { } remote) since[TimelineKind.Remote] = remote;
        if (scan.Admin?.SignInsSince is { } signIns) since[TimelineKind.SignIn] = since[TimelineKind.User] = signIns;
        return ([.. events.OrderByDescending(e => e.When)], since);
    }
}
