using System.Management;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Inspyct.Core.Windows;

/// <summary>Usuarios de la computadora y carpetas compartidas.</summary>
public static class Accounts
{
    public static IReadOnlyList<LocalUser> Users()
    {
        var admins = AdministratorIds();
        using var search = new ManagementObjectSearcher(@"root\cimv2", "SELECT Name, SID, Disabled FROM Win32_UserAccount WHERE LocalAccount=TRUE");
        using var results = search.Get();
        return [.. results.Cast<ManagementBaseObject>().Select(u =>
        {
            var sid = u["SID"] as string ?? "";
            return new LocalUser(u["Name"] as string ?? "", u["Disabled"] is false, admins.Contains(sid), sid.EndsWith("-501", StringComparison.Ordinal));
        })];
    }

    /// <summary>El grupo se busca por su número porque el nombre cambia con el idioma de Windows.</summary>
    private static HashSet<string> AdministratorIds()
    {
        var group = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null).Translate(typeof(NTAccount)).Value.Split('\\')[^1];
        var status = NetLocalGroupGetMembers(null, group, 0, out var buffer, -1, out var count, out _, 0);
        if (status != 0) throw new System.ComponentModel.Win32Exception(status);
        try { return [.. Enumerable.Range(0, count).Select(i => new SecurityIdentifier(Marshal.ReadIntPtr(buffer, i * nint.Size)).Value)]; }
        finally { NetApiBufferFree(buffer); }
    }

    public static IReadOnlyList<Share> Shares()
    {
        // Tipo 0: carpetas. Las que Windows crea para administrar tienen otro número.
        using var search = new ManagementObjectSearcher(@"root\cimv2", "SELECT Name, Path FROM Win32_Share WHERE Type=0");
        using var results = search.Get();
        return [.. results.Cast<ManagementBaseObject>().Select(s => new Share(s["Name"] as string ?? "", s["Path"] as string ?? "", EveryoneCanWrite(s["Name"] as string ?? "")))];
    }

    private static bool? EveryoneCanWrite(string share)
    {
        if (Reg.Value(Reg.Machine, @"SYSTEM\CurrentControlSet\Services\LanmanServer\Shares\Security", share) is not byte[] data) return null;
        var rules = new RawSecurityDescriptor(data, 0).DiscretionaryAcl;
        return rules is null || rules.OfType<CommonAce>().Any(a => a.AceQualifier == AceQualifier.AccessAllowed && (a.AccessMask & 2) != 0
            && (a.SecurityIdentifier.IsWellKnown(WellKnownSidType.WorldSid) || a.SecurityIdentifier.IsWellKnown(WellKnownSidType.AnonymousSid)
                || a.SecurityIdentifier.IsWellKnown(WellKnownSidType.BuiltinGuestsSid)));
    }

    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int NetLocalGroupGetMembers(string? server, string group, int level, out nint buffer, int maximum, out int read, out int total, nint resume);
    [DllImport("netapi32.dll")]
    private static extern int NetApiBufferFree(nint buffer);
}
