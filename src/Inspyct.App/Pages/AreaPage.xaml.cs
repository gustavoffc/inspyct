using System.IO;
using System.Windows;
using System.Windows.Controls;
using Inspyct.Core;
using Microsoft.Win32;

namespace Inspyct.App.Pages;

/// <summary>Los resultados de una pregunta: primero lo que hay para resolver.</summary>
public partial class AreaPage : UserControl, IPage
{
    private readonly MainWindow _window;
    private readonly AppState _state;
    private readonly Area _area;
    private readonly HashSet<string> _open = [];
    private readonly HashSet<string> _closed = [];

    public AreaPage(MainWindow window, AppState state, Area area)
    {
        (_window, _state, _area) = (window, state, area);
        InitializeComponent();
    }

    private void Back(object sender, RoutedEventArgs e) => _window.ShowHome();

    public void Refresh()
    {
        if (_state.Report is not { } report) return;
        var findings = report.Findings.Where(f => f.Area == _area).OrderBy(f => f.Status).ToList();
        Question.Text = Loc.Get($"area.{_area}");
        Summary.Text = Ui.Summary(findings);
        List.Children.Clear();

        foreach (var finding in findings.Where(f => f.Status != Status.Good))
        {
            var sheet = Ui.Sheet(Build(finding), new Thickness(22, 20, 22, 12));
            sheet.Margin = new Thickness(0, 0, 0, 12);
            List.Children.Add(sheet);
        }
        // Lo que está bien va junto y más chico: tranquiliza sin competir con lo importante.
        var good = new StackPanel();
        foreach (var finding in findings.Where(f => f.Status == Status.Good))
        {
            if (good.Children.Count > 0) good.Children.Add(Ui.Rule(new Thickness(40, 12, 0, 14)));
            good.Children.Add(Build(finding));
        }
        if (good.Children.Count > 0) List.Children.Add(Ui.Sheet(good, new Thickness(22, 20, 22, 16)));
    }

    private DockPanel Build(Finding finding)
    {
        var urgent = finding.Status != Status.Good;
        var mark = new StatusMark { Status = finding.Status, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 18, 0) };
        DockPanel.SetDock(mark, Dock.Left);
        var title = Ui.Text("H2", Loc.Get(finding.Title));
        if (!urgent) title.FontSize = 16;
        var content = new StackPanel { Children = { title, Ui.Text("Soft", Loc.Get(finding.Explain), new Thickness(0, 4, 0, 0)) } };
        if (finding.Acknowledged) content.Children.Add(Ui.Text("Small", Loc.Get("action.mine.tag"), new Thickness(0, 4, 0, 0)));

        var actions = Actions(finding);
        if (actions.Children.Count > 0) content.Children.Add(actions);
        if (urgent && finding.Steps.Count > 0) content.Children.Add(Steps(finding));
        if (finding.Details.Count > 0) content.Children.Add(Details(finding));
        return new DockPanel { Children = { mark, content } };
    }

    private WrapPanel Actions(Finding finding)
    {
        var panel = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        var urgent = finding.Status is Status.Fix or Status.Look;
        var primary = finding.Status == Status.Fix; // Se destaca un solo botón, y solo si hay algo para resolver.
        void Add(string key, Action action) { panel.Children.Add(Ui.Button(Loc.Get(key), action, primary)); primary = false; }

        if (finding.NeedsAdmin) Add("home.complete", async () => await _state.CheckAsync());
        if (finding.Fix is not null && !finding.Acknowledged) Add($"do.{finding.Fix.Kind}", () => Fix(finding));
        if (urgent && finding.LogPath is not null) Add("action.savelog", () => SaveLog(finding.LogPath));
        if (urgent && finding.ScanPath is not null) Add("action.scan", () => { _ = _state.ScanAsync(ScanKind.Folder, finding.ScanPath); _window.ShowAntivirus(); });
        if (finding.Open is { } target && finding.Status != Status.Good) Add($"open.{target}", () => Open(target, finding.OpenArgument));
        if (urgent && finding.Fingerprint.Length > 0) { primary = false; Add("action.mine", () => _state.Acknowledge(finding, true)); }
        if (finding.Acknowledged) Add("action.notmine", () => _state.Acknowledge(finding, false));
        return panel;
    }

    private async void Fix(Finding finding)
    {
        var request = finding.Fix!;
        var what = Loc.Get($"fix.{request.Kind}", request.Target.Split('\\')[^1] is { Length: > 0 } name && request.Kind == FixKind.ScheduledTask ? name : request.Target, request.Extra);
        var note = Loc.Get("fix.undo.note") + (Fixes.NeedsAdmin(request) && !_state.HasPermission ? " " + Loc.Get("fix.admin") : "");
        if (!await _window.AskAsync(Loc.Get("fix.title"), what, Loc.Get("fix.confirm"), note)) return;
        _window.Busy(Loc.Get("fix.working"));
        await _window.TellAsync(Loc.Get(await _state.FixAsync(finding)));
    }

    private async void Open(OpenTarget target, string argument)
    {
        if (Opener.Open(target, argument) is { } message) await _window.TellAsync(Loc.Get(message));
    }

    private async void SaveLog(string source)
    {
        var dialog = new SaveFileDialog { FileName = $"{Path.GetFileNameWithoutExtension(source)}-{DateTime.Now:yyyy-MM-dd}.txt", Filter = "TXT|*.txt" };
        if (dialog.ShowDialog(_window) != true) return;
        File.Copy(source, dialog.FileName, true);
        await _window.TellAsync(Loc.Get("action.saved"));
    }

    private Expander Steps(Finding finding)
    {
        var list = new StackPanel { MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left };
        for (var i = 0; i < finding.Steps.Count; i++)
        {
            var number = Ui.Text("Body", finding.Steps.Count == 1 ? "" : $"{i + 1}.", new Thickness(0, 0, 10, 6));
            DockPanel.SetDock(number, Dock.Left);
            list.Children.Add(new DockPanel { Children = { number, Ui.Text("Body", Loc.Get(finding.Steps[i]), new Thickness(0, 0, 0, 6)) } });
        }
        return Remember(new Expander { Header = Loc.Get("action.steps"), Content = list }, finding.Id + "|steps", finding.Status == Status.Fix);
    }

    private Expander Details(Finding finding)
    {
        var text = new TextBox
        {
            Text = string.Join(Environment.NewLine, finding.Details), IsReadOnly = true, BorderThickness = new Thickness(0), Background = null, TextWrapping = TextWrapping.Wrap,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"), FontSize = 12.5, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        text.SetResourceReference(ForegroundProperty, "InkSoft");
        System.Windows.Automation.AutomationProperties.SetName(text, Loc.Get("action.details"));
        // El cuadro se queda con la rueda del mouse aunque ya no tenga nada para bajar: se la devuelve a la página.
        text.PreviewMouseWheel += (_, e) =>
        {
            if (e.Delta > 0 ? text.VerticalOffset > 0 : text.VerticalOffset + text.ViewportHeight < text.ExtentHeight - 1) return;
            e.Handled = true;
            Scroll.ScrollToVerticalOffset(Scroll.VerticalOffset - e.Delta);
        };
        return Remember(new Expander { Header = Loc.Get("action.details"), Content = text }, finding.Id + "|details", false);
    }

    /// <summary>Lo que la persona abrió sigue abierto aunque la página se vuelva a dibujar.</summary>
    private Expander Remember(Expander expander, string id, bool open)
    {
        expander.Margin = new Thickness(0, 2, 0, 4);
        expander.IsExpanded = _open.Contains(id) || (open && !_closed.Contains(id));
        expander.Expanded += (_, _) => { _open.Add(id); _closed.Remove(id); };
        expander.Collapsed += (_, _) => { _open.Remove(id); _closed.Add(id); };
        return expander;
    }
}
