using System.Windows;
using System.Windows.Controls;
using Inspyct.Core;

namespace Inspyct.App.Pages;

public partial class HomePage : UserControl, IPage
{
    private readonly MainWindow _window;
    private readonly AppState _state;

    public HomePage(MainWindow window, AppState state)
    {
        (_window, _state) = (window, state);
        InitializeComponent();
    }

    private async void Check(object sender, RoutedEventArgs e) => await _state.CheckAsync();

    public void Refresh()
    {
        var showResult = _state is { Report: not null, IsChecking: false };
        Before.Visibility = showResult ? Visibility.Collapsed : Visibility.Visible;
        After.Visibility = showResult ? Visibility.Visible : Visibility.Collapsed;
        BigEye.IsLooking = _state.IsChecking;
        Intro.Visibility = _state.IsChecking ? Visibility.Collapsed : Visibility.Visible;
        AdminNote.Visibility = _state.HasPermission ? Visibility.Collapsed : Visibility.Visible;
        BigEye.Progress = _state.IsChecking ? (double)_state.Progress.Done / Math.Max(1, _state.Progress.Total) : 1;
        BeforeTitle.Text = !_state.IsChecking ? Loc.Get("home.title")
            : _state.IsWaitingForPermission ? Loc.Get("home.permission")
            : Loc.Get("home.checking", _state.Progress.Done, _state.Progress.Total);
        if (showResult) ShowResult(_state.Report!);
    }

    private void ShowResult(Report report)
    {
        Status[] order = [Status.Fix, Status.Look, Status.Good, Status.Unknown];
        var counts = order.ToDictionary(s => s, report.Count);
        ResultEye.Counts = counts;
        Verdict.Text = Loc.Get(counts[Status.Fix] > 0 ? "home.verdict.fix" : counts[Status.Look] > 0 ? "home.verdict.look" : "home.verdict.good");
        When.Text = Loc.Get("home.last", report.When);
        Missing.Visibility = report.Findings.Any(f => f.NeedsAdmin) ? Visibility.Visible : Visibility.Collapsed;

        Counts.Children.Clear();
        foreach (var status in order.Where(s => counts[s] > 0))
        {
            var mark = new StatusMark { Status = status, Width = 19, Height = 19, Margin = new Thickness(0, 0, 8, 0) };
            mark.SetResourceReference(StatusMark.CutProperty, "Paper");
            Counts.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 22, 6), Children = { mark, Ui.Text("Body", Loc.Get($"count.{status}", counts[status])) } });
        }

        Areas.Children.Clear();
        foreach (var area in Enum.GetValues<Area>())
        {
            var findings = report.Findings.Where(f => f.Area == area).ToList();
            var row = new DockPanel();
            var mark = new StatusMark { Status = Ui.Worst(findings), Margin = new Thickness(0, 0, 18, 0) };
            var arrow = Ui.Symbol("\uE76C", 13, "InkSoft");
            arrow.Margin = new Thickness(16, 0, 0, 0);
            var summary = Ui.Text("Soft", Ui.Summary(findings));
            summary.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(mark, Dock.Left);
            DockPanel.SetDock(arrow, Dock.Right);
            DockPanel.SetDock(summary, Dock.Right);
            foreach (var child in new UIElement[] { mark, arrow, summary }) row.Children.Add(child);
            row.Children.Add(Ui.Text("H2", Loc.Get($"area.{area}")));
            var button = new Button { Content = row };
            button.SetResourceReference(StyleProperty, "Row");
            System.Windows.Automation.AutomationProperties.SetName(button, $"{Loc.Get($"area.{area}")} {summary.Text}");
            button.Click += (_, _) => _window.ShowArea(area);
            Areas.Children.Add(button);
        }
    }
}
