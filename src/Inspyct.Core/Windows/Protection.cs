using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Inspyct.Core.Windows;

/// <summary>Antivirus, firewall, actualizaciones y protecciones de Windows.</summary>
public static class Protection
{
    /// <summary>Productos anotados en el Centro de seguridad de Windows.</summary>
    public static IReadOnlyList<AntivirusProduct> AntivirusProducts() => [.. Center("AntiVirusProduct").Select(p => Decode(p.Name, p.State))];

    public static IReadOnlyList<string> OtherFirewalls() => [.. Center("FirewallProduct").Select(p => Decode(p.Name, p.State)).Where(p => p.Active).Select(p => p.Name)];

    /// <summary>El estado es un número: el segundo byte dice si está prendido y el primero si está al día.</summary>
    internal static AntivirusProduct Decode(string name, uint state) => new(name,
        ((state >> 8) & 0xF0) == 0x10, (state & 0xF0) == 0, name.Contains("Defender", StringComparison.OrdinalIgnoreCase));

    private static List<(string Name, uint State)> Center(string type)
    {
        using var search = new ManagementObjectSearcher(@"root\SecurityCenter2", $"SELECT displayName, productState FROM {type}");
        using var results = search.Get();
        return [.. results.Cast<ManagementBaseObject>().Select(p => (p["displayName"] as string ?? "?", Convert.ToUInt32(p["productState"], CultureInfo.InvariantCulture)))];
    }

    public static WindowsVersion Version()
    {
        const string path = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        int.TryParse(Reg.String(Reg.Machine, path, "CurrentBuild"), out var build);
        var edition = Reg.String(Reg.Machine, path, "EditionID");
        // Las ediciones de empresa y las LTSC tienen otros plazos.
        var other = edition.Contains("Enterprise", StringComparison.OrdinalIgnoreCase) || edition.Contains("Education", StringComparison.OrdinalIgnoreCase)
            || edition.Contains("Server", StringComparison.OrdinalIgnoreCase) || edition.Contains("IoT", StringComparison.OrdinalIgnoreCase);
        return new WindowsVersion($"Windows {(build >= 22000 ? 11 : 10)} {Reg.String(Reg.Machine, path, "DisplayVersion")}".Trim(), build, other);
    }

    public static DateTime? LastUpdate()
    {
        using var search = new ManagementObjectSearcher(@"root\cimv2", "SELECT InstalledOn FROM Win32_QuickFixEngineering");
        using var results = search.Get();
        return results.Cast<ManagementBaseObject>()
            .Select(u => DateTime.TryParse(u["InstalledOn"] as string, CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var d) ? d : (DateTime?)null)
            .Max();
    }

    public static HardeningState Hardening()
    {
        const string policies = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
        var smart = Reg.String(Reg.Machine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer", "SmartScreenEnabled");
        var policy = Reg.Number(Reg.Machine, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableSmartScreen");
        return new HardeningState(
            Reg.Number(Reg.Machine, policies, "EnableLUA") != 0,
            Reg.Number(Reg.Machine, policies, "ConsentPromptBehaviorAdmin") != 0,
            // Sin valor quiere decir "como viene de fábrica": prendido.
            !smart.Equals("Off", StringComparison.OrdinalIgnoreCase) && policy != 0,
            Reg.Number(Reg.Machine, @"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled") is { } boot ? boot == 1 : null,
            DiskEncrypted());
    }

    /// <summary>El Explorador sabe si el disco está cifrado sin pedir permiso de administrador.</summary>
    private static bool? DiskEncrypted()
    {
        bool? result = null;
        var thread = new Thread(() =>
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
                object? value = shell.NameSpace(Path.GetPathRoot(Environment.SystemDirectory)).Self.ExtendedProperty("System.Volume.BitLockerProtection");
                // 1 cifrado, 3 cifrándose, 5 suspendido, 6 bloqueado; 0, 2 y 4 no protegen.
                if (value is not null) result = Convert.ToInt32(value, CultureInfo.InvariantCulture) is 1 or 3 or 6;
            }
            catch (Exception e) when (e is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or FormatException) { }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }
}
