using System.Net;

namespace Inspyct.Core.Rules;

/// <summary>¿Con quién se conecta?</summary>
public static class NetworkRules
{
    private static bool IsLoopback(string address) => IPAddress.TryParse(address, out var ip) && IPAddress.IsLoopback(ip);

    public static IEnumerable<Finding> Ports(IReadOnlyList<Endpoint> endpoints) => ByProgram(
        endpoints.Where(e => e.Listening && !IsLoopback(e.LocalAddress)).ToList(), "network.ports", e => $"{e.LocalPort}");

    public static IEnumerable<Finding> Connections(IReadOnlyList<Endpoint> endpoints) => ByProgram(
        endpoints.Where(e => !e.Listening && !IsLoopback(e.RemoteAddress)).ToList(), "network.connections", e => $"{e.RemoteAddress}:{e.RemotePort}");

    private static IEnumerable<Finding> ByProgram(List<Endpoint> endpoints, string key, Func<Endpoint, string> show)
    {
        var doubtful = endpoints.Where(e => e.Program is { Signature.IsDoubtful: true }).ToList();
        foreach (var group in doubtful.GroupBy(e => e.Program!.Path, StringComparer.OrdinalIgnoreCase))
        {
            var program = group.First().Program!;
            yield return Make.One($"{key}.{program.Path}", Area.Network, Status.Look, $"{key}.unsigned", program.FileName,
                string.Join(", ", group.Select(show).Distinct().Take(4))) with
            {
                Details = [program.Path, .. group.Select(show).Distinct()],
                Fingerprint = program.Path + program.Stamp,
                Open = OpenTarget.FileLocation,
                OpenArgument = program.Path,
                ScanPath = program.Path,
                Steps = [new("step.network.recognize"), new("step.scan")],
            };
        }
        var known = endpoints.Except(doubtful).ToList();
        yield return Make.Good(key, Area.Network, $"{key}.good", known.Select(e => e.ProcessName).Distinct().Count()) with
        {
            Details = [.. known.Select(e => $"{e.ProcessName}  {show(e)}").Distinct().Order()],
        };
    }

    public static IEnumerable<Finding> Proxy(ProxyState proxy)
    {
        if (!proxy.Enabled && proxy.AutoConfigUrl.Length == 0)
        {
            yield return Make.Good("network.proxy", Area.Network, "network.proxy.none");
            yield break;
        }
        var where = proxy.Enabled ? proxy.Server : proxy.AutoConfigUrl;
        yield return Make.One("network.proxy", Area.Network, Status.Look, "network.proxy.on", where) with
        {
            Details = [where],
            Fingerprint = where,
            Fix = new FixRequest(FixKind.Proxy),
            Open = OpenTarget.Proxy,
            Steps = [new("step.proxy.recognize")],
        };
    }

    public static IEnumerable<Finding> Dns(IReadOnlyList<string> servers)
    {
        yield return Make.Good("network.dns", Area.Network, servers.Count == 0 ? "network.dns.none" : "network.dns.list", string.Join(", ", servers)) with { Details = servers };
    }

    // Desviar estos sitios sirve para robar claves o para dejar a la computadora sin actualizaciones.
    private static readonly string[] Sensitive =
    [
        "microsoft.com", "windowsupdate.com", "windows.com", "live.com", "google.com", "gmail.com", "facebook.com", "instagram.com",
        "whatsapp.com", "apple.com", "icloud.com", "paypal.com", "amazon.com", "mercadolibre.com.ar", "mercadopago.com.ar", "mercadopago.com",
        "avast.com", "kaspersky.com", "eset.com", "malwarebytes.com", "bitdefender.com", "norton.com", "mcafee.com", "virustotal.com",
    ];

    public static IEnumerable<Finding> Hosts(IReadOnlyList<HostsEntry> entries)
    {
        static bool Matches(string host) => Sensitive.Any(s => host.Equals(s, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + s, StringComparison.OrdinalIgnoreCase));
        var hijacked = entries.Where(e => Matches(e.Host)).ToList();
        // Apuntar a esta misma computadora solo bloquea: es lo que hacen Docker y los bloqueadores de publicidad.
        var others = entries.Except(hijacked).Where(e => !IsLoopback(e.Address) && e.Address != "0.0.0.0" && !e.Host.EndsWith(".docker.internal", StringComparison.OrdinalIgnoreCase)).ToList();
        if (hijacked.Count > 0) yield return Group("network.hosts.hijack", Status.Fix, hijacked);
        if (others.Count > 0) yield return Group("network.hosts.some", Status.Look, others);
        if (hijacked.Count == 0 && others.Count == 0) yield return Make.Good("network.hosts", Area.Network, "network.hosts.none");

        static Finding Group(string key, Status status, List<HostsEntry> list) =>
            Make.One(key, Area.Network, status, key, list.Count, string.Join(", ", list.Select(e => e.Host).Take(3))) with
            {
                Details = [.. list.Select(e => $"{e.Address}  {e.Host}")],
                Fingerprint = Make.Join(list.Select(e => e.Address + e.Host)),
                Open = OpenTarget.FileLocation,
                OpenArgument = Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts"),
                Steps = [new("step.hosts.review"), new("step.scan.full")],
            };
    }

    public static IEnumerable<Finding> FirewallRules(IReadOnlyList<FirewallRule> rules)
    {
        var programs = rules.DistinctBy(r => r.Program.Path, StringComparer.OrdinalIgnoreCase).ToList();
        var unsigned = programs.Where(r => r.Program.Signature.IsDoubtful).ToList();
        var missing = programs.Where(r => r.Program.Signature.State == SignatureState.Missing).ToList();
        if (unsigned.Count > 0)
            yield return Make.One("network.firewall.unsigned", Area.Network, Status.Look, "network.firewall.unsigned", unsigned.Count,
                string.Join(", ", unsigned.Select(r => r.Program.FileName).Distinct().Take(4))) with
            {
                Details = [.. unsigned.Select(r => $"{r.Name}  {r.Program.Path}")],
                Fingerprint = Make.Join(unsigned.Select(r => r.Program.Path)),
                Open = OpenTarget.FirewallRules,
                Steps = [new("step.firewall.review")],
            };
        // Windows junta permisos de versiones viejas en todas las computadoras: se cuentan, pero no son una alarma.
        if (unsigned.Count == 0)
            yield return Make.Good("network.firewall", Area.Network, "network.firewall.good", programs.Count - missing.Count);
        if (missing.Count > 0)
            yield return Make.Good("network.firewall.missing", Area.Network, "network.firewall.missing", missing.Count) with
            {
                Details = [.. missing.Select(r => $"{r.Name}  {r.Program.Path}")],
                Open = OpenTarget.FirewallRules,
            };
    }

    public static IEnumerable<Finding> Wifi(WifiSecurity security)
    {
        yield return security switch
        {
            WifiSecurity.Open => Bad("network.wifi.open"),
            WifiSecurity.Old => Bad("network.wifi.old"),
            WifiSecurity.Good => Make.Good("network.wifi", Area.Network, "network.wifi.good"),
            WifiSecurity.NotWifi => Make.Good("network.wifi", Area.Network, "network.wifi.cable"),
            _ => Make.One("network.wifi", Area.Network, Status.Unknown, "network.wifi.unknown"),
        };

        static Finding Bad(string key) => Make.One("network.wifi", Area.Network, Status.Fix, key) with
        {
            Fingerprint = key,
            Open = OpenTarget.Wifi,
            Steps = [new("step.wifi.home"), new("step.wifi.public")],
        };
    }
}
