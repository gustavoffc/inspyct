using System.Windows;
using System.Windows.Controls;
using Inspyct.Core;

namespace Inspyct.App.Pages;

/// <summary>Cada cambio que hizo la app, con su botón para volver atrás.</summary>
public partial class ChangesPage : UserControl, IPage
{
    private readonly MainWindow _window;
    private readonly AppState _state;

    public ChangesPage(MainWindow window, AppState state) { (_window, _state) = (window, state); InitializeComponent(); }

    public void Refresh()
    {
        Empty.Visibility = _state.Store.Changes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        List.Children.Clear();
        foreach (var change in _state.Store.Changes)
        {
            FrameworkElement side = change.Undone ? Ui.Text("Soft", Loc.Get("changes.undone")) : Ui.Button(Loc.Get("changes.undo"), () => Undo(change));
            side.VerticalAlignment = VerticalAlignment.Center;
            side.Margin = new Thickness(20, 0, 0, 0);
            DockPanel.SetDock(side, Dock.Right);
            var target = change.Request.Kind == FixKind.ScheduledTask ? change.Request.Target.Split('\\')[^1] : change.Request.Target;
            var text = new StackPanel
            {
                Children =
                {
                    Ui.Text("H2", Loc.Get(new Text(change.TitleKey, [.. change.TitleArgs]))),
                    Ui.Text("Soft", Loc.Get($"fix.{change.Request.Kind}", target, change.Request.Extra), new Thickness(0, 3, 0, 0)),
                    Ui.Text("Small", change.When.ToString("g", Texts.Culture(Loc.Current.Language)), new Thickness(0, 6, 0, 0)),
                },
            };
            var sheet = Ui.Sheet(new DockPanel { Children = { side, text } }, new Thickness(22, 18, 22, 18));
            sheet.Margin = new Thickness(0, 0, 0, 12);
            List.Children.Add(sheet);
        }
    }

    private async void Undo(Change change)
    {
        _window.Busy(Loc.Get("fix.working"));
        await _window.TellAsync(Loc.Get(await _state.UndoAsync(change)));
    }
}
