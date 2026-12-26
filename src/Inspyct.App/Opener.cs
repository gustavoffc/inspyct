using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Inspyct.Core;

namespace Inspyct.App;

/// <summary>Abre lugares de Windows y del navegador. Las direcciones son fijas: ninguna sale de lo encontrado en la revisión.</summary>
public static class Opener
{
    /// <summary>Devuelve un aviso para la persona, o null si se abrió sin nada que explicar.</summary>
    public static Text? Open(OpenTarget target, string argument)
    {
        try
        {
            switch (target)
            {
                case OpenTarget.BrowserExtensions: return Browser(argument, "extensions");
                case OpenTarget.BrowserNotifications: return Browser(argument, "notifications");
                case OpenTarget.BrowserSitePermissions: return Browser(argument.Split('|')[0], argument.Split('|')[^1]);
                case OpenTarget.FileLocation:
                    if (!File.Exists(argument)) return new Text("fix.gone");
                    Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{argument}\""))?.Dispose();
                    return null;
                default:
                    Process.Start(new ProcessStartInfo(Address(target)) { UseShellExecute = true })?.Dispose();
                    return null;
            }
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException) { return new Text("open.failed"); }
    }

    private static string Address(OpenTarget target) => target switch
    {
        OpenTarget.Apps => "ms-settings:appsfeatures",
        OpenTarget.WindowsUpdate => "ms-settings:windowsupdate",
        OpenTarget.CameraPrivacy => "ms-settings:privacy-webcam",
        OpenTarget.MicrophonePrivacy => "ms-settings:privacy-microphone",
        OpenTarget.LocationPrivacy => "ms-settings:privacy-location",
        OpenTarget.WindowsSecurity => "windowsdefender:",
        OpenTarget.RemoteDesktop => "ms-settings:remotedesktop",
        OpenTarget.UserAccountControl => "UserAccountControlSettings.exe",
        OpenTarget.SharedFolders => "fsmgmt.msc",
        OpenTarget.Users => "ms-settings:otherusers",
        OpenTarget.Wifi => "ms-settings:network-wifi",
        OpenTarget.Encryption => "ms-settings:deviceencryption",
        OpenTarget.FirewallRules => "wf.msc",
        OpenTarget.Proxy => "ms-settings:network-proxy",
        _ => throw new ArgumentOutOfRangeException(nameof(target)),
    };

    /// <summary>Chrome y Edge no dejan que otro programa abra sus páginas internas: se copia la dirección y se abre el navegador.</summary>
    private static Text Browser(string browser, string page)
    {
        var (program, address) = (browser, page) switch
        {
            ("Firefox", "extensions") => ("firefox.exe", "about:addons"),
            ("Firefox", _) => ("firefox.exe", "about:preferences#privacy"),
            ("Edge", "extensions") => ("msedge.exe", "edge://extensions"),
            ("Edge", _) => ("msedge.exe", $"edge://settings/content/{page}"),
            (_, "extensions") => ("chrome.exe", "chrome://extensions"),
            _ => ("chrome.exe", $"chrome://settings/content/{page}"),
        };
        Clipboard.SetText(address);
        Process.Start(new ProcessStartInfo(program) { UseShellExecute = true })?.Dispose();
        return new Text("open.copied");
    }
}
