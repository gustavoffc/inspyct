using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace Inspyct.Tests;

/// <summary>Todo texto tiene que leerse bien en los dos temas: al menos 4,5 a 1 contra su fondo.</summary>
public class ContrastTests
{
    public static TheoryData<string, string, string> Pairs()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var theme in new[] { "Light", "Dark" })
        {
            foreach (var back in new[] { "Paper", "Surface", "Hover" })
                foreach (var ink in new[] { "Ink", "InkSoft", "Accent", "StatusFix", "StatusLook", "StatusGood", "StatusUnknown" }) data.Add(theme, ink, back);
            data.Add(theme, "AccentInk", "Accent");
            data.Add(theme, "AccentInk", "AccentHover");
            data.Add(theme, "BrandInk", "Brand");
            data.Add(theme, "BrandInk", "BrandHover");
            data.Add(theme, "BrandInkSoft", "Brand");
            data.Add(theme, "MarkerInk", "Marker");
            data.Add(theme, "MarkerInk", "BrandInk");
        }
        return data;
    }

    [Theory, MemberData(nameof(Pairs))]
    public void Text_is_readable(string theme, string ink, string back)
    {
        var colors = Colors(theme);
        double a = Light(colors[ink]), b = Light(colors[back]);
        var contrast = (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
        Assert.True(contrast >= 4.5, $"{contrast:0.00}");
    }

    private static Dictionary<string, string> Colors(string theme, [CallerFilePath] string here = "")
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var file = Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src", "Inspyct.App", "Themes", $"{theme}.xaml");
        return XDocument.Load(file).Root!.Elements().ToDictionary(e => e.Attribute(x + "Key")!.Value, e => e.Attribute("Color")!.Value);
    }

    private static double Light(string color)
    {
        double Channel(int at) { var v = Convert.ToInt32(color.Substring(at, 2), 16) / 255.0; return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }
        return .2126 * Channel(1) + .7152 * Channel(3) + .0722 * Channel(5);
    }
}
