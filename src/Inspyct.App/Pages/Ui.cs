using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Inspyct.Core;

namespace Inspyct.App.Pages;

/// <summary>Piezas chicas que se repiten en las páginas.</summary>
internal static class Ui
{
    public static TextBlock Text(string style, string text, Thickness margin = default)
    {
        var block = new TextBlock { Text = text, Margin = margin };
        block.SetResourceReference(FrameworkElement.StyleProperty, style);
        return block;
    }

    public static TextBlock Symbol(string glyph, double size, string brush)
    {
        var block = new TextBlock { Text = glyph, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.FontFamilyProperty, "Symbols");
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    public static Button Button(string text, Action action, bool primary = false)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 0, 10, 8) };
        if (primary) button.SetResourceReference(FrameworkElement.StyleProperty, "Primary");
        button.Click += (_, _) => action();
        return button;
    }

    public static Border Sheet(UIElement child, Thickness padding = default)
    {
        var border = new Border { Child = child, CornerRadius = new CornerRadius(10), Padding = padding };
        border.SetResourceReference(Border.BackgroundProperty, "Surface");
        return border;
    }

    public static Border Rule(Thickness margin)
    {
        var line = new Border { Height = 1, Margin = margin };
        line.SetResourceReference(Border.BackgroundProperty, "Line");
        return line;
    }

    /// <summary>"1 para resolver, 2 para mirar". Lo que está bien se nombra solo si no hay otra cosa.</summary>
    public static string Summary(IEnumerable<Finding> findings)
    {
        var counts = findings.GroupBy(f => f.Status).ToDictionary(g => g.Key, g => g.Count());
        var parts = new[] { Status.Fix, Status.Look, Status.Unknown }.Where(counts.ContainsKey).Select(s => Loc.Get($"count.{s}", counts[s])).ToList();
        return parts.Count == 0 ? Loc.Get("status.Good") : string.Join(", ", parts);
    }

    public static Status Worst(IEnumerable<Finding> findings) => findings.Select(f => f.Status).DefaultIfEmpty(Status.Good).Min();
}
