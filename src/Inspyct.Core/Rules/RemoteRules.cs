namespace Inspyct.Core.Rules;

/// <summary>¿Puede entrar alguien?</summary>
public static class RemoteRules
{
    private const int BurstSize = 10;
    private static readonly TimeSpan BurstWindow = TimeSpan.FromMinutes(10);

    public static IEnumerable<Finding> Tools(IReadOnlyList<RemoteTool> tools)
    {
        if (tools.Count == 0)
        {
            yield return Make.Good("remote.tools", Area.Access, "remote.tools.none");
            yield break;
        }
        foreach (var tool in tools)
        {
            var status = tool.Unattended ? Status.Fix : Status.Look;
            var key = tool.Unattended ? "remote.tools.unattended" : "remote.tools.present";
            yield return Make.One($"remote.tools.{tool.Id}", Area.Access, status, key, tool.Name) with
            {
                Details = Make.Lines(tool.Path, tool.Running ? $"{tool.Name}: running" : null, tool.LogPath),
                Fingerprint = $"{tool.Path}|{tool.Unattended}",
                Open = OpenTarget.Apps,
                LogPath = tool.LogPath,
                Steps = [new("step.remote.known"), new("step.remote.savelog"), new("step.remote.uninstall", tool.Name), new("step.passwords")],
            };
        }
    }

    public static IEnumerable<Finding> Sessions(IReadOnlyList<RemoteTool> tools)
    {
        foreach (var tool in tools.Where(t => t.Sessions.Count > 0))
        {
            var last = tool.Sessions.MaxBy(s => s.Start)!;
            yield return Make.One($"remote.sessions.{tool.Id}", Area.Access, Status.Look, "remote.sessions.found",
                tool.Name, tool.Sessions.Count, last.Start, last.Who) with
            {
                Details = [.. tool.Sessions.OrderByDescending(s => s.Start).Take(50).Select(s => $"{s.Start:yyyy-MM-dd HH:mm}  {s.Who}")],
                Fingerprint = $"{last.Start:O}",
                LogPath = tool.LogPath,
                Steps = [new("step.sessions.compare"), new("step.sessions.unknown"), new("step.passwords")],
            };
        }
        if (tools.All(t => t.Sessions.Count == 0))
            yield return Make.Good("remote.sessions", Area.Access, "remote.sessions.none");
    }

    public static IEnumerable<Finding> RemoteDesktop(RemoteDesktopState state)
    {
        if (!state.Enabled)
            yield return Make.Good("remote.desktop", Area.Access, "remote.desktop.off");
        else
            yield return Make.One("remote.desktop", Area.Access,
                state.RequiresSignInFirst ? Status.Look : Status.Fix,
                state.RequiresSignInFirst ? "remote.desktop.on" : "remote.desktop.weak") with
            {
                Fix = new FixRequest(FixKind.RemoteDesktop),
                Open = OpenTarget.RemoteDesktop,
                Fingerprint = $"{state.RequiresSignInFirst}",
            };

        if (state.Sessions.Count > 0)
        {
            var last = state.Sessions.MaxBy(s => s.Start)!;
            yield return Make.One("remote.desktop.sessions", Area.Access, Status.Look, "remote.desktop.sessions",
                state.Sessions.Count, last.Start, last.Who) with
            {
                Details = [.. state.Sessions.OrderByDescending(s => s.Start).Take(50).Select(s => $"{s.Start:yyyy-MM-dd HH:mm}  {s.Who}")],
                Fingerprint = $"{last.Start:O}",
                Steps = [new("step.sessions.compare"), new("step.sessions.unknown"), new("step.passwords")],
            };
        }
    }

    /// <summary>Windows la trae encendida y nadie entra sin una invitación, así que no es una alarma.</summary>
    public static IEnumerable<Finding> RemoteAssistance(bool enabled)
    {
        yield return enabled
            ? Make.Good("remote.assistance", Area.Access, "remote.assistance.on") with { Fix = new FixRequest(FixKind.RemoteAssistance) }
            : Make.Good("remote.assistance", Area.Access, "remote.assistance.off");
    }

    public static IEnumerable<Finding> RemoteServices(IReadOnlyList<ServiceState> services)
    {
        var active = services.Where(s => s.Running || s.AutoStart).ToList();
        foreach (var service in active)
            yield return Make.One($"remote.service.{service.Name}", Area.Access, Status.Look, "remote.service.on", service.DisplayName) with
            {
                Details = [$"{service.Name}: running={service.Running}, auto={service.AutoStart}"],
                Fingerprint = "on",
                Fix = new FixRequest(FixKind.Service, service.Name),
            };
        if (active.Count == 0) yield return Make.Good("remote.service", Area.Access, "remote.service.off");
    }

    public static IEnumerable<Finding> SignIns(AdminData? admin)
    {
        if (admin is null)
        {
            yield return Make.NeedsAdmin("remote.signins", Area.Access, "remote.signins.unknown");
            yield break;
        }
        // Las direcciones de esta misma computadora no son visitas.
        var remote = admin.SignIns.Where(s => s.From.Length > 0 && s.From is not ("127.0.0.1" or "::1" or "-")).OrderBy(s => s.When).ToList();
        var burst = FindBurst(remote.Where(s => !s.Success).ToList());
        if (burst is { } b)
        {
            var entered = remote.FirstOrDefault(s => s.Success && s.When >= b.Start && s.When <= b.End.AddHours(1)
                && (s.From == b.From || s.User.Equals(b.User, StringComparison.OrdinalIgnoreCase)));
            yield return Make.One("remote.signins.burst", Area.Access, entered is null ? Status.Look : Status.Fix,
                entered is null ? "remote.signins.burst" : "remote.signins.entered", b.Count, b.Start, b.From) with
            {
                Details = Lines(remote),
                Fingerprint = $"{b.Start:O}",
                Steps = [new("step.passwords.windows"), new("step.remote.close"), new("step.passwords")],
            };
        }
        var visits = remote.Where(s => s.Success && s.RemoteDesktop).ToList();
        if (visits.Count > 0)
        {
            var last = visits[^1];
            yield return Make.One("remote.signins.visits", Area.Access, Status.Look, "remote.signins.visits", visits.Count, last.When, last.From) with
            {
                Details = Lines(visits),
                Fingerprint = $"{last.When:O}",
                Steps = [new("step.sessions.compare"), new("step.sessions.unknown"), new("step.passwords")],
            };
        }
        if (burst is null && visits.Count == 0)
            yield return Make.Good("remote.signins", Area.Access, "remote.signins.none", admin.SignInsSince ?? DateTime.Today);
    }

    private static IReadOnlyList<string> Lines(IEnumerable<SignIn> signIns) =>
        [.. signIns.OrderByDescending(s => s.When).Take(50).Select(s => $"{s.When:yyyy-MM-dd HH:mm:ss}  {(s.Success ? "OK" : "failed")}  {s.User}  {s.From}")];

    private static (DateTime Start, DateTime End, int Count, string From, string User)? FindBurst(List<SignIn> failures)
    {
        for (var first = 0; first + BurstSize <= failures.Count; first++)
        {
            var end = first + BurstSize - 1;
            if (failures[end].When - failures[first].When > BurstWindow) continue;
            while (end + 1 < failures.Count && failures[end + 1].When - failures[end].When <= BurstWindow) end++;
            return (failures[first].When, failures[end].When, end - first + 1, failures[first].From, failures[first].User);
        }
        return null;
    }

    public static IEnumerable<Finding> Users(IReadOnlyList<LocalUser> users, AdminData? admin, DateTime now)
    {
        var alarms = false;
        if (users.FirstOrDefault(u => u.IsGuest && u.Enabled) is { } guest)
        {
            alarms = true;
            yield return Make.One("users.guest", Area.Access, Status.Fix, "users.guest", guest.Name) with { Fix = new FixRequest(FixKind.Guest), Open = OpenTarget.Users };
        }
        var admins = users.Where(u => u is { Enabled: true, IsAdmin: true }).Select(u => u.Name).Order().ToList();
        if (admins.Count > 1)
        {
            alarms = true;
            yield return Make.One("users.admins", Area.Access, Status.Look, "users.admins", admins.Count, string.Join(", ", admins)) with
            {
                Fingerprint = string.Join("|", admins),
                Open = OpenTarget.Users,
                Steps = [new("step.users.review")],
            };
        }
        foreach (var created in admin?.UsersCreated.Where(u => now - u.When < TimeSpan.FromDays(30)) ?? [])
        {
            alarms = true;
            yield return Make.One($"users.new.{created.Name}", Area.Access, Status.Look, "users.new", created.Name, created.When, created.By) with
            {
                Fingerprint = $"{created.When:O}",
                Open = OpenTarget.Users,
                Steps = [new("step.users.review")],
            };
        }
        if (!alarms) yield return Make.Good("users", Area.Access, "users.good", users.Count(u => u.Enabled));
    }

    public static IEnumerable<Finding> Shares(IReadOnlyList<Share> shares)
    {
        if (shares.Count == 0) yield return Make.Good("shares", Area.Access, "shares.none");
        foreach (var share in shares)
        {
            var open = share.EveryoneCanWrite == true;
            yield return Make.One($"shares.{share.Name}", Area.Access, open ? Status.Fix : Status.Look, open ? "shares.open" : "shares.some", share.Name) with
            {
                Details = [share.Path],
                Fingerprint = $"{share.Path}|{open}",
                Open = OpenTarget.SharedFolders,
                Steps = [new("step.shares.stop")],
            };
        }
    }
}
