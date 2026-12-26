using System.Globalization;
using System.Text.Json;

namespace Inspyct.Core;

/// <summary>Traducciones. Cada idioma es un archivo en la carpeta Texts.</summary>
public static class Texts
{
    public static readonly IReadOnlyList<string> Languages = ["en", "es"];

    private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> Tables =
        Languages.ToDictionary(l => l, Load);

    private static IReadOnlyDictionary<string, string> Load(string language)
    {
        using var stream = typeof(Texts).Assembly.GetManifestResourceStream($"Texts.{language}.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    public static IReadOnlyDictionary<string, string> Table(string language) =>
        Tables.TryGetValue(language, out var table) ? table : Tables["en"];

    public static CultureInfo Culture(string language) =>
        CultureInfo.GetCultureInfo(language == "es" ? "es-AR" : "en-US");

    public static string Get(string language, Text text)
    {
        if (!Table(language).TryGetValue(text.Key, out var format)) return $"[{text.Key}]";
        if (text.Args.Length == 0) return format;
        var culture = Culture(language);
        return string.Format(culture, format, [.. text.Args.Select(a => Format(a, language, culture))]);
    }

    public static string Get(string language, string key, params object[] args) => Get(language, new Text(key, args));

    private static object Format(object arg, string language, CultureInfo culture) => arg switch
    {
        Text inner => Get(language, inner),
        DateTime { TimeOfDay.Ticks: 0 } day => day.ToString("d", culture),
        DateTime moment => moment.ToString("g", culture),
        _ => arg,
    };
}
