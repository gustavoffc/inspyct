using Microsoft.Win32;

namespace Inspyct.Core.Windows;

/// <summary>Quién usó la cámara, el micrófono y la ubicación. Windows guarda solo el último uso de cada programa.</summary>
public static class Privacy
{
    private const string Store = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    public static IReadOnlyList<DeviceUse> Uses()
    {
        var uses = new List<DeviceUse>();
        foreach (var (device, name) in new[] { (DeviceKind.Camera, "webcam"), (DeviceKind.Microphone, "microphone"), (DeviceKind.Location, "location") })
            foreach (var root in new[] { Reg.User, Reg.Machine })
            {
                using var key = Reg.Open(root, Store + name);
                foreach (var app in key?.GetSubKeyNames() ?? [])
                {
                    if (app == "NonPackaged") continue;
                    if (Read(key!, app) is { } times) uses.Add(new DeviceUse(device, PackageName(app), null, times.Start, times.End));
                }
                using var desktop = Reg.Open(root, Store + name + @"\NonPackaged");
                foreach (var app in desktop?.GetSubKeyNames() ?? [])
                {
                    if (Read(desktop!, app) is not { } times) continue;
                    var path = app.Replace('#', '\\');
                    uses.Add(new DeviceUse(device, Programs.FriendlyName(path), Signatures.Describe(path), times.Start, times.End));
                }
            }
        return uses;
    }

    private static (DateTime Start, DateTime? End)? Read(RegistryKey parent, string name)
    {
        using var key = Reg.Open(parent, name);
        if (key?.GetValue("LastUsedTimeStart") is not long start || start <= 0) return null;
        var end = key.GetValue("LastUsedTimeStop") as long? ?? 0;
        return (DateTime.FromFileTime(start), end == 0 ? null : DateTime.FromFileTime(end));
    }

    private static string PackageName(string family)
    {
        try
        {
            var package = new global::Windows.Management.Deployment.PackageManager().FindPackagesForUser("", family).FirstOrDefault();
            if (package?.DisplayName is { Length: > 0 } name) return name;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException or FileNotFoundException) { }
        var id = family.Split('_')[0];
        return id[(id.LastIndexOf('.') + 1)..];
    }
}
