using System.Windows;
using System.Windows.Controls;

namespace Inspyct.App.Pages;

/// <summary>Para qué es la app, qué no hace y que nada sale de la computadora. Aparece antes de poder usarla.</summary>
public partial class WelcomePage : UserControl, IPage
{
    private readonly MainWindow _window;
    private readonly AppState _state;

    public WelcomePage(MainWindow window, AppState state)
    {
        (_window, _state) = (window, state);
        InitializeComponent();
        StartButton.Visibility = state.Store.Settings.WelcomeSeen ? Visibility.Collapsed : Visibility.Visible;
    }

    public void Refresh()
    {
        Points.Children.Clear();
        foreach (var (key, glyph) in new[] { ("what", "\uE721"), ("private", "\uE72E"), ("reads", "\uED1A"), ("changes", "\uE7A7"), ("limits", "\uE946") })
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
            var icon = Ui.Symbol(glyph, 20, "Accent");
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 3, 18, 0);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            row.Children.Add(new StackPanel { Children = { Ui.Text("H2", Loc.Get($"welcome.{key}.t")), Ui.Text("Soft", Loc.Get($"welcome.{key}.d"), new Thickness(0, 3, 0, 0)) } });
            Points.Children.Add(row);
        }
    }

    private void Begin(object sender, RoutedEventArgs e)
    {
        _state.Store.Save(_state.Store.Settings with { WelcomeSeen = true });
        _window.ShowHome();
    }
}
