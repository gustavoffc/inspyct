using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Inspyct.Core;

namespace Inspyct.App;

/// <summary>
/// El ojo: logo y gráfico a la vez. Mientras revisa, mira de un lado a otro y el iris se va llenando.
/// Al terminar, el iris se divide según cuánto hay de cada estado.
/// </summary>
public sealed class Eye : FrameworkElement
{
    private static DependencyProperty Prop<T>(string name, T value, PropertyChangedCallback? changed = null) => DependencyProperty.Register(name, typeof(T), typeof(Eye),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, changed));

    public static readonly DependencyProperty CountsProperty = Prop<IReadOnlyDictionary<Status, int>?>(nameof(Counts), null);
    public static readonly DependencyProperty ProgressProperty = Prop(nameof(Progress), 1.0);
    public static readonly DependencyProperty GazeProperty = Prop(nameof(Gaze), 0.0);
    public static readonly DependencyProperty IsLookingProperty = Prop(nameof(IsLooking), false, (d, _) => ((Eye)d).Animate());
    public static readonly DependencyProperty OutlineProperty = Prop<Brush>(nameof(Outline), Brushes.Black);
    public static readonly DependencyProperty WhiteProperty = Prop<Brush>(nameof(White), Brushes.White);
    public static readonly DependencyProperty IrisProperty = Prop<Brush>(nameof(Iris), Brushes.Blue);
    public static readonly DependencyProperty TrackProperty = Prop<Brush>(nameof(Track), Brushes.LightGray);
    public static readonly DependencyProperty PupilProperty = Prop<Brush>(nameof(Pupil), Brushes.Black);

    public IReadOnlyDictionary<Status, int>? Counts { get => (IReadOnlyDictionary<Status, int>?)GetValue(CountsProperty); set => SetValue(CountsProperty, value); }
    public double Progress { get => (double)GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
    public double Gaze { get => (double)GetValue(GazeProperty); set => SetValue(GazeProperty, value); }
    public bool IsLooking { get => (bool)GetValue(IsLookingProperty); set => SetValue(IsLookingProperty, value); }
    public Brush Outline { get => (Brush)GetValue(OutlineProperty); set => SetValue(OutlineProperty, value); }
    public Brush White { get => (Brush)GetValue(WhiteProperty); set => SetValue(WhiteProperty, value); }
    public Brush Iris { get => (Brush)GetValue(IrisProperty); set => SetValue(IrisProperty, value); }
    public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public Brush Pupil { get => (Brush)GetValue(PupilProperty); set => SetValue(PupilProperty, value); }

    private void Animate()
    {
        // Si la persona desactivó las animaciones en Windows, el ojo se queda quieto.
        if (!IsLooking || !SystemParameters.ClientAreaAnimation) { BeginAnimation(GazeProperty, null); return; }
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        BeginAnimation(GazeProperty, new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromSeconds(3.6),
            RepeatBehavior = RepeatBehavior.Forever,
            KeyFrames =
            {
                new EasingDoubleKeyFrame(0, KeyTime.FromPercent(0)),
                new EasingDoubleKeyFrame(-1, KeyTime.FromPercent(.18), ease),
                new EasingDoubleKeyFrame(-1, KeyTime.FromPercent(.42)),
                new EasingDoubleKeyFrame(1, KeyTime.FromPercent(.62), ease),
                new EasingDoubleKeyFrame(1, KeyTime.FromPercent(.86)),
                new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1), ease),
            },
        });
    }

    protected override void OnRender(DrawingContext dc)
    {
        double height = Math.Min(ActualHeight, ActualWidth / 1.72), width = height * 1.72;
        if (height <= 0) return;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var line = height * .055;

        // Forma de almendra: dos arcos iguales.
        double half = width / 2 - line, lid = height / 2 - line, radius = (half * half + lid * lid) / (2 * lid);
        var almond = new StreamGeometry();
        using (var g = almond.Open())
        {
            g.BeginFigure(new Point(center.X - half, center.Y), true, true);
            g.ArcTo(new Point(center.X + half, center.Y), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, true);
            g.ArcTo(new Point(center.X - half, center.Y), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, true);
        }
        almond.Freeze();
        dc.DrawGeometry(White, null, almond);

        dc.PushClip(almond);
        var middle = new Point(center.X + Gaze * width * .17, center.Y);
        double outer = height * .385, thick = outer * .36, ring = outer - thick / 2;
        dc.DrawEllipse(null, new Pen(Track, thick), middle, ring, ring);
        if (Counts is { } counts && counts.Values.Sum() > 0) DrawCounts(dc, middle, ring, thick, counts);
        else DrawArc(dc, Iris, middle, ring, thick, 0, 360 * Math.Clamp(Progress, 0, 1));
        dc.DrawEllipse(Pupil, null, middle, outer * .4, outer * .4);
        dc.DrawEllipse(White, null, new Point(middle.X + outer * .15, middle.Y - outer * .15), outer * .1, outer * .1);
        dc.Pop();
        dc.DrawGeometry(null, new Pen(Outline, line) { LineJoin = PenLineJoin.Round }, almond);
    }

    private void DrawCounts(DrawingContext dc, Point middle, double ring, double thick, IReadOnlyDictionary<Status, int> counts)
    {
        const double gap = 5, smallest = 12;
        var parts = new[] { Status.Fix, Status.Look, Status.Unknown, Status.Good }.Where(s => counts.GetValueOrDefault(s) > 0).ToList();
        var space = 360 - (parts.Count > 1 ? gap * parts.Count : 0);
        // Uno entre cuarenta casi no se vería: cada parte tiene un mínimo.
        var spare = space - smallest * parts.Count;
        double total = parts.Sum(s => counts[s]), angle = 0;
        foreach (var status in parts)
        {
            var sweep = parts.Count == 1 ? 360 : smallest + spare * counts[status] / total;
            DrawArc(dc, (Brush)FindResource($"Status{status}"), middle, ring, thick, angle, sweep);
            angle += sweep + gap;
        }
    }

    private static void DrawArc(DrawingContext dc, Brush brush, Point c, double radius, double thick, double from, double sweep)
    {
        var pen = new Pen(brush, thick);
        if (sweep >= 359.9) { dc.DrawEllipse(null, pen, c, radius, radius); return; }
        if (sweep <= 0) return;
        Point At(double degrees) => new(c.X + radius * Math.Sin(degrees * Math.PI / 180), c.Y - radius * Math.Cos(degrees * Math.PI / 180));
        var arc = new StreamGeometry();
        using (var g = arc.Open())
        {
            g.BeginFigure(At(from), false, false);
            g.ArcTo(At(from + sweep), new Size(radius, radius), 0, sweep > 180, SweepDirection.Clockwise, true, false);
        }
        dc.DrawGeometry(null, pen, arc);
    }
}

/// <summary>Marca de estado. Cada uno tiene su forma, para quien no distingue los colores.</summary>
public sealed class StatusMark : FrameworkElement
{
    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(nameof(Status), typeof(Status), typeof(StatusMark),
        new FrameworkPropertyMetadata(Status.Good, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CutProperty = DependencyProperty.Register(nameof(Cut), typeof(Brush), typeof(StatusMark),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public StatusMark() { Width = Height = 22; SetResourceReference(CutProperty, "Surface"); }
    public Status Status { get => (Status)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }
    /// <summary>Color del dibujo recortado; no hace falta tocarlo.</summary>
    public Brush Cut { get => (Brush)GetValue(CutProperty); set => SetValue(CutProperty, value); }

    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new Peer(this);
    private sealed class Peer(StatusMark owner) : System.Windows.Automation.Peers.FrameworkElementAutomationPeer(owner)
    {
        protected override string GetNameCore() => Loc.Get($"status.{owner.Status}");
        protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() => System.Windows.Automation.Peers.AutomationControlType.Image;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var brush = (Brush)FindResource($"Status{Status}");
        var cut = new Pen(Cut, 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        dc.PushTransform(new ScaleTransform(ActualWidth / 22, ActualHeight / 22));
        switch (Status)
        {
            case Status.Fix: // Rombo con signo de exclamación.
                dc.DrawGeometry(brush, new Pen(brush, 3) { LineJoin = PenLineJoin.Round }, Geometry.Parse("M11,2 L20,11 L11,20 L2,11 Z"));
                dc.DrawLine(cut, new Point(11, 6.5), new Point(11, 11.5));
                dc.DrawEllipse(Cut, null, new Point(11, 15.4), 1.5, 1.5);
                break;
            case Status.Look: // Ojo abierto.
                dc.DrawGeometry(brush, new Pen(brush, 1.5) { LineJoin = PenLineJoin.Round }, Geometry.Parse("M1,11 A12,12 0 0 1 21,11 A12,12 0 0 1 1,11 Z"));
                dc.DrawEllipse(Cut, null, new Point(11, 11), 4, 4);
                dc.DrawEllipse(brush, null, new Point(11, 11), 1.8, 1.8);
                break;
            case Status.Good: // Círculo con tilde.
                dc.DrawEllipse(brush, null, new Point(11, 11), 10, 10);
                dc.DrawGeometry(null, cut, Geometry.Parse("M6.4,11.4 L9.7,14.6 L15.6,7.8"));
                break;
            default: // Aro cortado con un signo de pregunta.
                dc.DrawEllipse(null, new Pen(brush, 2) { DashStyle = new DashStyle([2.2, 1.6], 0) }, new Point(11, 11), 9, 9);
                var ask = new Pen(brush, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawGeometry(null, ask, Geometry.Parse("M8.4,8.8 A2.7,2.7 0 1 1 11.9,11.2 Q11,11.6 11,12.7"));
                dc.DrawEllipse(brush, null, new Point(11, 15.8), 1.25, 1.25);
                break;
        }
        dc.Pop();
    }
}
