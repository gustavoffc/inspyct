using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Inspyct.Core.Windows;

/// <summary>Puertos, conexiones, proxy, DNS, hosts, firewall y wifi.</summary>
public static class Network
{
    public static IReadOnlyList<Endpoint> Endpoints()
    {
        var rows = new List<Endpoint>();
        var names = new Dictionary<int, (string Name, Program? Program)>();
        // Cada fila de la tabla de Windows mide 24 bytes en IPv4 y 56 en IPv6.
        Read(2, 24, r => (Address(r.AsSpan(4, 4)), Port(r, 8), Address(r.AsSpan(12, 4)), Port(r, 16), Int(r, 0), Int(r, 20)));
        Read(23, 56, r => (Address(r.AsSpan(0, 16)), Port(r, 20), Address(r.AsSpan(24, 16)), Port(r, 44), Int(r, 48), Int(r, 52)));
        return rows;

        void Read(int family, int size, Func<byte[], (string Local, int LocalPort, string Remote, int RemotePort, int State, int Pid)> parse)
        {
            var length = 0;
            GetExtendedTcpTable(0, ref length, false, family, 5, 0);
            length += 4096;
            var buffer = Marshal.AllocHGlobal(length);
            try
            {
                if (GetExtendedTcpTable(buffer, ref length, false, family, 5, 0) != 0) throw new NetworkInformationException();
                var count = Marshal.ReadInt32(buffer);
                var row = new byte[size];
                for (var i = 0; i < count; i++)
                {
                    Marshal.Copy(buffer + 4 + i * size, row, 0, size);
                    var r = parse(row);
                    // 2 = esperando conexiones, 5 = conectado. El resto son conexiones cerrándose.
                    if (r.State is not (2 or 5)) continue;
                    var (name, program) = Owner(r.Pid);
                    rows.Add(new Endpoint(r.Local, r.LocalPort, r.Remote, r.RemotePort, r.State == 2, r.Pid, program, name));
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        (string, Program?) Owner(int pid)
        {
            if (names.TryGetValue(pid, out var known)) return known;
            var path = Programs.PathOf(pid);
            string name;
            try { using var process = Process.GetProcessById(pid); name = process.ProcessName; }
            catch (ArgumentException) { name = $"PID {pid}"; }
            return names[pid] = (name, path is null ? null : Signatures.Describe(path));
        }

        static string Address(ReadOnlySpan<byte> bytes) => new IPAddress(bytes).ToString();
        static int Port(byte[] row, int at) => BinaryPrimitives.ReadUInt16BigEndian(row.AsSpan(at));
        static int Int(byte[] row, int at) => BitConverter.ToInt32(row, at);
    }

    internal const string InternetSettings = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Internet Settings";

    public static ProxyState Proxy() => new(
        Reg.Number(Reg.User, InternetSettings, "ProxyEnable") == 1,
        Reg.String(Reg.User, InternetSettings, "ProxyServer"),
        Reg.String(Reg.User, InternetSettings, "AutoConfigURL"));

    public static IReadOnlyList<string> DnsServers() =>
        [.. NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0)
            .SelectMany(n => n.GetIPProperties().DnsAddresses).Select(a => a.ToString()).Distinct()];

    public static IReadOnlyList<HostsEntry> Hosts() => Hosts(File.ReadLines(Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts")));

    internal static IReadOnlyList<HostsEntry> Hosts(IEnumerable<string> lines) =>
        [.. lines.Select(l => l.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length > 1).SelectMany(p => p.Skip(1).Select(host => new HostsEntry(p[0], host)))
            .Where(e => !e.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))];

    private static dynamic FirewallPolicy() => Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")!)!;

    public static IReadOnlyDictionary<int, bool> FirewallProfiles()
    {
        var policy = FirewallPolicy();
        return Rules.ProtectionRules.FirewallProfiles.ToDictionary(p => p, p => (bool)policy.FirewallEnabled[p]);
    }

    internal static void SetFirewall(int profile, bool on) => FirewallPolicy().FirewallEnabled[profile] = on;

    /// <summary>Programas a los que el firewall les deja recibir conexiones.</summary>
    public static IReadOnlyList<FirewallRule> FirewallRules()
    {
        var found = new Dictionary<string, FirewallRule>(StringComparer.OrdinalIgnoreCase);
        foreach (dynamic rule in FirewallPolicy().Rules)
        {
            if (!(bool)rule.Enabled || (int)rule.Direction != 1 || (int)rule.Action != 1) continue;
            if ((string?)rule.ApplicationName is not { Length: > 3 } raw || raw.Equals("System", StringComparison.OrdinalIgnoreCase)) continue;
            var path = Environment.ExpandEnvironmentVariables(raw);
            if (!found.ContainsKey(path)) found[path] = new FirewallRule((string?)rule.Name ?? "", Signatures.Describe(path));
        }
        return [.. found.Values];
    }

    public static WifiSecurity Wifi()
    {
        var profile = global::Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile();
        if (profile is null || !profile.IsWlanConnectionProfile) return WifiSecurity.NotWifi;
        return profile.NetworkSecuritySettings.NetworkAuthenticationType.ToString() switch
        {
            "None" or "Open80211" => profile.NetworkSecuritySettings.NetworkEncryptionType.ToString() is "None" ? WifiSecurity.Open : WifiSecurity.Old,
            "SharedKey80211" or "Wpa" or "WpaPsk" or "WpaNone" => WifiSecurity.Old,
            "Unknown" => WifiSecurity.Unknown,
            // RSNA es WPA2; SAE, OWE y los de empresa son WPA3.
            _ => WifiSecurity.Good,
        };
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(nint table, ref int size, bool order, int family, int tableClass, uint reserved);
}
