using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Inspyct.Core;
using Microsoft.Win32;

namespace Inspyct.App;

public static class Theme
{
    private static ThemeChoice _choice;
    public static bool IsDark { get; private set; }

    static Theme() => SystemEvents.UserPreferenceChanged += (_, e) =>
    {
        if (e.Category == UserPreferenceCategory.General && _choice == ThemeChoice.System)
            Application.Current?.Dispatcher.BeginInvoke(() => Apply(ThemeChoice.System));
    };

    public static void Apply(ThemeChoice choice)
    {
        _choice = choice;
        IsDark = choice == ThemeChoice.Dark || (choice == ThemeChoice.System && WindowsIsDark());
        var name = IsDark ? "Dark" : "Light";
        Application.Current.Resources.MergedDictionaries[0] = new ResourceDictionary { Source = new Uri($"pack://application:,,,/inSPYct;component/Themes/{name}.xaml") };
        foreach (Window window in Application.Current.Windows) PaintTitleBar(window);
    }

    private static bool WindowsIsDark() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    public static void PaintTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        var dark = IsDark ? 1 : 0;
        if (handle != 0) DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
