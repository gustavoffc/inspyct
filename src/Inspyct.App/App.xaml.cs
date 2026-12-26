using System.Windows;
using Inspyct.Core;

namespace Inspyct.App;

public partial class App : Application
{
    /// <summary>Aparte del arranque de WPF, para que la herramienta de fotos no abra la app de verdad.</summary>
    public void Open()
    {
        var state = new AppState(new Store());
        Loc.Current.Language = state.Store.Settings.Language;
        Theme.Apply(state.Store.Settings.Theme);
        var window = new MainWindow(state);
        DispatcherUnhandledException += (_, error) =>
        {
            error.Handled = true;
            _ = window.TellAsync(Loc.Get("ui.error", error.Exception.Message));
        };
        window.Show();
    }
}
