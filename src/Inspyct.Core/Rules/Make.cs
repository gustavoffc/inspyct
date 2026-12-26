namespace Inspyct.Core.Rules;

/// <summary>Atajos para armar resultados. Cada clave tiene un título (".t") y una explicación (".d").</summary>
internal static class Make
{
    public static Finding One(string id, Area area, Status status, string key, params object[] args) =>
        new(id, area, status, new Text(key + ".t", args), new Text(key + ".d", args));

    public static Finding Good(string id, Area area, string key, params object[] args) => One(id, area, Status.Good, key, args);

    public static Finding NeedsAdmin(string id, Area area, string key) => One(id, area, Status.Unknown, key) with { NeedsAdmin = true };

    public static IReadOnlyList<string> Lines(params string?[] lines) => [.. lines.Where(l => !string.IsNullOrEmpty(l)).Select(l => l!)];

    public static string Join(IEnumerable<string> values) => string.Join("|", values.Order(StringComparer.OrdinalIgnoreCase));
}

/// <summary>Carpetas donde un programa serio casi nunca vive, pero uno malicioso sí.</summary>
internal static class RiskyPlaces
{
    private static readonly string[] Folders =
    [
        Path.GetTempPath().TrimEnd('\\'),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"),
        KnownFolders.Downloads,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments), ".."),
    ];

    private static readonly string[] Full = [.. Folders.Select(Path.GetFullPath).Select(f => f.TrimEnd('\\') + "\\")];

    public static bool Contains(string path) => Full.Any(f => path.StartsWith(f, StringComparison.OrdinalIgnoreCase));
}
