using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Inspyct.Core;
using Inspyct.Core.Windows;
using Microsoft.Win32;

namespace Inspyct.App.Pages;

/// <summary>Lo que se muestra del antivirus, ya leído.</summary>
public sealed record AntivirusView(AntivirusProduct? Product, DefenderState? Defender, IReadOnlyList<Threat> Threats)
{
    public static AntivirusView Read()
    {
        var products = Protection.AntivirusProducts();
        var active = products.FirstOrDefault(p => p is { Active: true, IsDefender: false }) ?? products.FirstOrDefault(p => p.Active);
        return active is { IsDefender: true } ? new(active, Antivirus.State(), Antivirus.Threats()) : new(active, null, []);
    }
}

public partial class AntivirusPage : UserControl, IPage
{
    private readonly MainWindow _window;
    private readonly AppState _state;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private AntivirusView? _view;
    private bool _updating;
    private bool _wasScanning;
    private Text? _message;

    public AntivirusPage(MainWindow window, AppState state, AntivirusView? view = null)
    {
        (_window, _state, _view) = (window, state, view);
        InitializeComponent();
        _clock.Tick += (_, _) => ShowElapsed();
        Loaded += async (_, _) => { if (_view is null) await ReloadAsync(); };
        Unloaded += (_, _) => _clock.Stop();
    }

    private async Task ReloadAsync()
    {
        _view = await Task.Run(AntivirusView.Read);
        Refresh();
    }

    public void Refresh()
    {
        var scanning = _state.Scanning is not null;
        if (_wasScanning && !scanning) _ = ReloadAsync();
        _wasScanning = scanning;

        var defender = _view?.Defender;
        Mark.Visibility = _view is null ? Visibility.Hidden : Visibility.Visible;
        Mark.Status = _view?.Product is null || defender is { RealTime: false } ? Status.Fix : Status.Good;
        State.Text = _view switch
        {
            null => "",
            { Product: null } => Loc.Get("av.none"),
            { Product.IsDefender: false } v => Loc.Get("av.other", v.Product!.Name),
            _ => Loc.Get(defender is { RealTime: false } ? "av.off" : "av.on"),
        };
        UpdateRow.Visibility = defender?.SignaturesUpdated is null ? Visibility.Collapsed : Visibility.Visible;
        if (defender?.SignaturesUpdated is { } updated) Updated.Text = Loc.Get("av.updated", updated);
        UpdateButton.Content = Loc.Get(_updating ? "av.updating" : "av.update");
        UpdateButton.IsEnabled = !_updating;

        var message = _state.ScanMessage ?? _message;
        Message.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        if (message is not null) MessageText.Text = Loc.Get(message);

        Running.Visibility = scanning ? Visibility.Visible : Visibility.Collapsed;
        Options.Visibility = scanning || defender is null ? Visibility.Collapsed : Visibility.Visible;
        ScanEye.IsLooking = scanning;
        if (scanning)
        {
            StopButton.Content = Loc.Get(_state.IsStopping ? "av.stopping" : "av.stop");
            StopButton.IsEnabled = !_state.IsStopping;
            ShowElapsed();
            _clock.Start();
        }
        else _clock.Stop();
        ShowOptions();
        ShowThreats();
    }

    private void ShowElapsed()
    {
        Elapsed.Text = Loc.Get("av.running", Loc.Duration(DateTime.Now - _state.ScanStarted));
        var before = _state.Scanning switch { ScanKind.Quick => _view?.Defender?.QuickScanTook, ScanKind.Full => _view?.Defender?.FullScanTook, _ => null };
        Previous.Text = (before is { } took ? Loc.Get("av.before", Loc.Duration(took)) + " " : "") + Loc.Get("av.nopercent");
    }

    private void ShowOptions()
    {
        OptionList.Children.Clear();
        foreach (var (key, button, action) in new (string, string, Action)[]
        {
            ("Quick", "av.scan", () => Start(ScanKind.Quick)), ("Full", "av.scan", () => Start(ScanKind.Full)),
            ("Folder", "av.choose", ChooseFolder), ("Offline", "av.restart", Offline),
        })
        {
            if (OptionList.Children.Count > 0) OptionList.Children.Add(Ui.Rule(new Thickness(0, 16, 0, 16)));
            var press = Ui.Button(Loc.Get(button), action, key == "Quick");
            press.Margin = new Thickness(24, 0, 0, 0);
            press.MinWidth = 160;
            press.VerticalAlignment = VerticalAlignment.Center;
            System.Windows.Automation.AutomationProperties.SetName(press, $"{Loc.Get(button)}: {Loc.Get($"av.{key}.t")}");
            DockPanel.SetDock(press, Dock.Right);
            OptionList.Children.Add(new DockPanel { Children = { press, new StackPanel { Children = { Ui.Text("H2", Loc.Get($"av.{key}.t")), Ui.Text("Soft", Loc.Get($"av.{key}.d"), new Thickness(0, 2, 0, 0)) } } } });
        }
    }

    private void ShowThreats()
    {
        ThreatList.Children.Clear();
        var threats = _view?.Threats ?? [];
        if (threats.Count == 0) { ThreatList.Children.Add(Ui.Text("Soft", Loc.Get("av.threats.none"))); return; }
        if (threats.Any(t => t.Active)) ThreatList.Children.Add(Ui.Button(Loc.Get("av.remove"), Remove, true));
        foreach (var threat in threats.OrderByDescending(t => t.Active).ThenByDescending(t => t.When))
        {
            var mark = new StatusMark { Status = threat.Active ? Status.Fix : Status.Good, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 18, 0) };
            DockPanel.SetDock(mark, Dock.Left);
            var severity = Loc.Get($"av.severity.{(threat.Severity is 1 or 2 or 4 or 5 ? threat.Severity : 0)}");
            var content = new StackPanel { Children = { Ui.Text("H2", threat.Name), Ui.Text("Soft", $"{severity}. {Loc.Get(threat.Active ? "av.threat.active" : "av.threat.handled")}.{(threat.When is { } w ? $" {w.ToString("g", Texts.Culture(Loc.Current.Language))}" : "")}") } };
            foreach (var file in threat.Files) content.Children.Add(Ui.Text("Small", file));
            var sheet = Ui.Sheet(new DockPanel { Children = { mark, content } }, new Thickness(22, 18, 22, 18));
            sheet.Margin = new Thickness(0, 0, 0, 10);
            ThreatList.Children.Add(sheet);
        }
    }

    private async void Start(ScanKind kind, string? path = null) { _message = null; await _state.ScanAsync(kind, path); }
    private async void Stop(object sender, RoutedEventArgs e) => await _state.StopScanAsync();

    private void ChooseFolder()
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(_window) == true) Start(ScanKind.Folder, dialog.FolderName);
    }

    private async void Offline()
    {
        if (!await _window.AskAsync(Loc.Get("av.offline.title"), Loc.Get("av.offline.text"), Loc.Get("av.restart"), _state.HasPermission ? "" : Loc.Get("fix.admin"))) return;
        _message = await _state.OfflineScanAsync();
        Refresh();
    }

    private async void Remove() { _message = await _state.RemoveThreatsAsync(); await ReloadAsync(); }

    private async void Update(object sender, RoutedEventArgs e)
    {
        (_updating, _message) = (true, null);
        Refresh();
        try { await Antivirus.UpdateAsync(); }
        catch (Exception error) { _message = new Text("av.update.failed", error.Message); }
        _updating = false;
        await ReloadAsync();
    }
}
