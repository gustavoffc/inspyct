using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Inspyct.Core;

namespace Inspyct.App.Pages;

/// <summary>Todo lo que tiene fecha, del más nuevo al más viejo.</summary>
public partial class TimelinePage : UserControl, IPage
{
    private const int PageSize = 60;
    private readonly AppState _state;
    private readonly HashSet<TimelineKind> _kinds = [];
    private DateTime? _day;
    private int _limit = PageSize;

    private static readonly Dictionary<TimelineKind, string> Glyphs = new()
    {
        [TimelineKind.Remote] = "\uE8AF", [TimelineKind.SignIn] = "\uE77B", [TimelineKind.Installed] = "\uE896", [TimelineKind.Camera] = "\uE722",
        [TimelineKind.Microphone] = "\uE720", [TimelineKind.Threat] = "\uE7BA", [TimelineKind.Power] = "\uE7E8", [TimelineKind.User] = "\uE8FA",
    };

    public TimelinePage(MainWindow window, AppState state) { _state = state; InitializeComponent(); }

    private IEnumerable<TimelineEvent> Filtered => _state.Report!.Timeline.Where(e => _kinds.Count == 0 || _kinds.Contains(e.Kind));

    public void Refresh()
    {
        var ready = _state.Report is not null;
        First.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        Body.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        if (!ready) return;

        var report = _state.Report!;
        Filters.Children.Clear();
        AddChip(Loc.Get("timeline.all"), _kinds.Count == 0, () => _kinds.Clear());
        foreach (var kind in Enum.GetValues<TimelineKind>().Where(k => report.Timeline.Any(e => e.Kind == k)))
            AddChip(Loc.Get($"kind.{kind}"), _kinds.Contains(kind), () => { if (!_kinds.Remove(kind)) _kinds.Add(kind); });

        var culture = Texts.Culture(Loc.Current.Language);
        Day.Text = _day?.ToString("ddd d MMM yyyy", culture) ?? Loc.Get("timeline.anyday");
        AnyDay.Visibility = _day is null ? Visibility.Hidden : Visibility.Visible;
        Older.IsEnabled = Neighbor(-1) is not null;
        Newer.IsEnabled = Neighbor(1) is not null;
        Note.Text = NoteFor(report);
        Note.Visibility = Note.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        var events = Filtered.Where(e => _day is null || e.When.Date == _day).ToList();
        List.Children.Clear();
        if (events.Count == 0) List.Children.Add(Ui.Text("Soft", Loc.Get("timeline.empty"), new Thickness(0, 18, 0, 0)));
        foreach (var day in events.Take(_limit).GroupBy(e => e.When.Date))
        {
            List.Children.Add(Ui.Text("H2", day.Key.ToString("D", culture), new Thickness(0, 22, 0, 8)));
            var rows = new StackPanel();
            foreach (var item in day) rows.Children.Add(Row(item));
            List.Children.Add(Ui.Sheet(rows, new Thickness(20, 12, 20, 12)));
        }
        More.Visibility = events.Count > _limit ? Visibility.Visible : Visibility.Collapsed;
    }

    private string NoteFor(Report report)
    {
        if (_kinds.Count != 1) return "";
        var kind = _kinds.Single();
        if (kind is TimelineKind.Camera or TimelineKind.Microphone) return Loc.Get("timeline.lastuse");
        return report.Since.TryGetValue(kind, out var since) ? Loc.Get("timeline.since", since.Date) : "";
    }

    private static DockPanel Row(TimelineEvent item)
    {
        var culture = Texts.Culture(Loc.Current.Language);
        var time = Ui.Text("Soft", item.DateOnly ? "" : item.When.ToString("t", culture));
        time.Width = 76;
        var icon = Ui.Symbol(Glyphs[item.Kind], 16, item.Kind is TimelineKind.Threat ? "StatusFix" : "Accent");
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 4, 16, 0);
        DockPanel.SetDock(time, Dock.Left);
        DockPanel.SetDock(icon, Dock.Left);
        var text = new StackPanel { Children = { Ui.Text("Body", Loc.Get(item.Title)) } };
        if (item.Detail.Length > 0) text.Children.Add(Ui.Text("Small", item.Detail));
        return new DockPanel { Margin = new Thickness(0, 6, 0, 6), Children = { time, icon, text } };
    }

    private void AddChip(string text, bool on, Action toggle)
    {
        var chip = new ToggleButton { Content = text, IsChecked = on };
        chip.SetResourceReference(StyleProperty, "Chip");
        void Changed(object sender, RoutedEventArgs e) { toggle(); _limit = PageSize; Refresh(); }
        chip.Checked += Changed;
        chip.Unchecked += Changed;
        Filters.Children.Add(chip);
    }

    /// <summary>Salta al día siguiente o anterior que tenga algo, sin pasar por los vacíos.</summary>
    private DateTime? Neighbor(int direction)
    {
        var days = Filtered.Select(e => e.When.Date).Distinct();
        if (_day is null) return direction < 0 ? days.Select(d => (DateTime?)d).Max() : null;
        return direction < 0 ? days.Where(d => d < _day).Select(d => (DateTime?)d).Max() : days.Where(d => d > _day).Select(d => (DateTime?)d).Min();
    }

    private void Step(object sender, RoutedEventArgs e) { _day = Neighbor(sender == Older ? -1 : 1) ?? _day; Refresh(); }
    private void ClearDay(object sender, RoutedEventArgs e) { _day = null; Refresh(); }
    private void ShowMore(object sender, RoutedEventArgs e) { _limit += PageSize; Refresh(); }
}
