using System.Diagnostics.Eventing.Reader;
using System.Xml.Linq;

namespace Inspyct.Core.Windows;

/// <summary>Registros de eventos de Windows.</summary>
public static class Events
{
    private const string RemoteDesktopLog = "Microsoft-Windows-TerminalServices-LocalSessionManager/Operational";

    private static IEnumerable<(DateTime When, int Id, XElement Xml)> Query(string log, string filter, int limit)
    {
        using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName, filter) { ReverseDirection = true });
        for (var i = 0; i < limit; i++)
        {
            using var record = reader.ReadEvent();
            if (record is null) yield break;
            yield return (record.TimeCreated ?? DateTime.MinValue, record.Id, XElement.Parse(record.ToXml()));
        }
    }

    private static string Field(XElement xml, string name) =>
        xml.Descendants().FirstOrDefault(e => (string?)e.Attribute("Name") == name || (e.Name.LocalName == name && !e.HasElements && e.Parent?.Name.LocalName != "System"))?.Value ?? "";

    /// <summary>Fecha del evento más viejo que queda: antes de eso no hay cómo saber.</summary>
    public static DateTime? Oldest(string log)
    {
        try
        {
            using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName));
            using var record = reader.ReadEvent();
            return record?.TimeCreated;
        }
        catch (Exception e) when (e is EventLogException or UnauthorizedAccessException) { return null; }
    }

    public static DateTime? OldestRemoteDesktop() => Oldest(RemoteDesktopLog);

    /// <summary>21 es entrar y 25 es volver a una sesión abierta. "LOCAL" es alguien sentado en la computadora.</summary>
    public static IReadOnlyList<RemoteSession> RemoteDesktopSessions()
    {
        try
        {
            return [.. Query(RemoteDesktopLog, "*[System[(EventID=21 or EventID=25)]]", 2000)
                .Select(e => (e.When, User: Field(e.Xml, "User"), Address: Field(e.Xml, "Address")))
                .Where(e => e.Address.Length > 0 && !e.Address.Equals("LOCAL", StringComparison.OrdinalIgnoreCase))
                .Select(e => new RemoteSession("Remote Desktop", e.When, null, $"{e.User} ({e.Address})"))];
        }
        catch (EventLogNotFoundException) { return []; }
    }

    public static IReadOnlyList<TimelineEvent> Power() =>
        WithoutRepeats(Query("System", "*[System[(EventID=1074 or EventID=6005 or EventID=6008)]]", 400).Select(e => e.Id switch
        {
            1074 => new TimelineEvent(e.When, TimelineKind.Power, new Text("timeline.power.restart"), Reason(e.Xml)),
            6008 => new TimelineEvent(e.When, TimelineKind.Power, new Text("timeline.power.crash")),
            _ => new TimelineEvent(e.When, TimelineKind.Power, new Text("timeline.power.start")),
        }));

    /// <summary>Windows anota dos o tres veces el mismo apagado: queda uno, con el programa que lo pidió primero.</summary>
    internal static IReadOnlyList<TimelineEvent> WithoutRepeats(IEnumerable<TimelineEvent> events)
    {
        var list = new List<TimelineEvent>();
        foreach (var item in events.OrderBy(e => e.When))
            if (!list.Any(e => e.Title.Key == item.Title.Key && item.When - e.When < TimeSpan.FromMinutes(3))) list.Add(item);
        list.Reverse();
        return list;
    }

    private static string Reason(XElement xml) => Path.GetFileName(Field(xml, "param1").Split(" (")[0]);

    /// <summary>Solo funciona con permiso de administrador.</summary>
    public static (IReadOnlyList<SignIn> SignIns, DateTime? Since) SignIns()
    {
        // 3 es entrar por la red y 10 por Escritorio remoto. Sentarse adelante no interesa acá.
        const string remote = "(EventData[Data[@Name='LogonType']='3'] or EventData[Data[@Name='LogonType']='10'])";
        var list = Query("Security", $"*[System[(EventID=4624 or EventID=4625)] and {remote}]", 5000)
            .Select(e => new SignIn(e.When, Field(e.Xml, "TargetUserName"), Field(e.Xml, "IpAddress"), e.Id == 4624, Field(e.Xml, "LogonType") == "10"))
            .ToList();
        return (list, Oldest("Security"));
    }

    /// <summary>Solo funciona con permiso de administrador.</summary>
    public static IReadOnlyList<UserCreated> UsersCreated() =>
        [.. Query("Security", "*[System[(EventID=4720)]]", 100).Select(e => new UserCreated(e.When, Field(e.Xml, "TargetUserName"), Field(e.Xml, "SubjectUserName")))];
}
