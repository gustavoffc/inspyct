using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Inspyct.App.Pages;
using Inspyct.Core;

namespace Inspyct.App;

/// <summary>Una página se vuelve a dibujar cuando cambia el idioma o lo que la app sabe.</summary>
public interface IPage { void Refresh(); }

public partial class MainWindow : Window
{
    private readonly AppState _state;
    private TaskCompletionSource<bool>? _answer;
    private object? _justChosen;
    private bool _quiet = true; // Marcar una opción desde el código no cuenta como que la eligió la persona.

    public MainWindow(AppState state)
    {
        _state = state;
        InitializeComponent();
        SourceInitialized += (_, _) => Theme.PaintTitleBar(this);
        _state.Changed += RefreshPage;
        Loc.Current.Changed += RefreshPage;
        (state.Store.Settings.Language == "es" ? LanguageEs : LanguageEn).IsChecked = true;
        (state.Store.Settings.Theme switch { ThemeChoice.Light => ThemeLight, ThemeChoice.Dark => ThemeDark, _ => ThemeSystem }).IsChecked = true;
        _quiet = false;
        if (state.Store.Settings.WelcomeSeen) ShowHome(); else ShowWelcome();
    }

    private void RefreshPage() => (Host.Content as IPage)?.Refresh();

    public void Show(FrameworkElement page)
    {
        Host.Content = page;
        (page as IPage)?.Refresh();
    }

    public void ShowHome() { Menu.Visibility = Visibility.Visible; Mark(NavCheck); Show(new HomePage(this, _state)); }
    public void ShowAntivirus() { Mark(NavAntivirus); Show(new AntivirusPage(this, _state)); }
    private void Mark(RadioButton option) { _quiet = true; option.IsChecked = true; _quiet = false; }
    public void ShowArea(Area area) => Show(new AreaPage(this, _state, area));

    private void ShowWelcome()
    {
        // La primera vez no hay nada más para hacer que leer esto.
        Menu.Visibility = _state.Store.Settings.WelcomeSeen ? Visibility.Visible : Visibility.Collapsed;
        Show(new WelcomePage(this, _state));
    }

    // Se navega al quedar elegida la opción, no al hacer clic: así también funciona con un lector de pantalla.
    private void Navigate(object sender, RoutedEventArgs e)
    {
        if (_quiet) return;
        _justChosen = sender;
        Dispatcher.BeginInvoke(() => _justChosen = null);
        Go(sender);
    }

    /// <summary>Un clic en la opción que ya estaba elegida vuelve al principio de esa sección.</summary>
    private void NavigateAgain(object sender, RoutedEventArgs e) { if (_justChosen != sender) Go(sender); }

    private void Go(object sender)
    {
        if (sender == NavCheck) ShowHome();
        else if (sender == NavAntivirus) ShowAntivirus();
        else if (sender == NavTimeline) Show(new TimelinePage(this, _state));
        else if (sender == NavChanges) Show(new ChangesPage(this, _state));
        else ShowWelcome();
    }

    private void ChangeLanguage(object sender, RoutedEventArgs e)
    {
        if (_quiet) return;
        var language = sender == LanguageEs ? "es" : "en";
        _state.Store.Save(_state.Store.Settings with { Language = language });
        Loc.Current.Language = language;
    }

    private void ChangeTheme(object sender, RoutedEventArgs e)
    {
        if (_quiet) return;
        var theme = sender == ThemeLight ? ThemeChoice.Light : sender == ThemeDark ? ThemeChoice.Dark : ThemeChoice.System;
        _state.Store.Save(_state.Store.Settings with { Theme = theme });
        Theme.Apply(theme);
        RefreshPage();
    }

    public Task<bool> AskAsync(string title, string text, string yes, string note = "") => OverlayAsync(title, text, yes, note, true);
    public Task TellAsync(string text) => OverlayAsync("", text, Loc.Get("ui.ok"), "", false);

    /// <summary>Mientras se hace un cambio no se puede apretar otra cosa. Lo cierra el aviso siguiente.</summary>
    public void Busy(string text)
    {
        _ = OverlayAsync("", text, "", "", false);
        OverlayYes.Visibility = Visibility.Collapsed;
    }

    private Task<bool> OverlayAsync(string title, string text, string yes, string note, bool cancel)
    {
        _answer?.TrySetResult(false);
        (OverlayTitle.Text, OverlayText.Text, OverlayNote.Text, OverlayYes.Content) = (title, text, note, yes);
        OverlayTitle.Visibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        OverlayNote.Visibility = note.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        OverlayYes.Visibility = Visibility.Visible;
        OverlayNo.Visibility = cancel ? Visibility.Visible : Visibility.Collapsed;
        Overlay.Visibility = Visibility.Visible;
        // En una confirmación, Enter no hace el cambio sin querer: arranca parado en "Cancelar".
        Dispatcher.BeginInvoke(() => (cancel ? OverlayNo : OverlayYes).Focus());
        _answer = new TaskCompletionSource<bool>();
        return _answer.Task;
    }

    private void OverlayAnswer(object sender, RoutedEventArgs e) => CloseOverlay(sender == OverlayYes);
    private void OverlayKey(object sender, KeyEventArgs e) { if (e.Key == Key.Escape && OverlayYes.IsVisible) CloseOverlay(false); }
    internal void CloseOverlayForShots() => CloseOverlay(false);
    private void CloseOverlay(bool answer) { Overlay.Visibility = Visibility.Collapsed; _answer?.TrySetResult(answer); }
}
