namespace Inspyct.Core.Windows;

/// <summary>Separa el programa de sus argumentos en las líneas que Windows guarda en el registro.</summary>
public static class CommandLine
{
    private static readonly string SystemFolder = Environment.GetFolderPath(Environment.SpecialFolder.System);
    private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    public static (string Program, string Arguments) Parse(string? command) => Parse(command, File.Exists);

    /// <param name="exists">Se puede reemplazar en las pruebas.</param>
    public static (string Program, string Arguments) Parse(string? command, Func<string, bool> exists)
    {
        var text = Environment.ExpandEnvironmentVariables(command ?? "").Trim();
        if (text.Length == 0) return ("", "");
        if (text.StartsWith(@"\??\", StringComparison.Ordinal)) text = text[4..];

        if (text[0] == '"')
        {
            var close = text.IndexOf('"', 1);
            return close < 0
                ? (Resolve(text[1..], exists), "")
                : (Resolve(text[1..close], exists), text[(close + 1)..].Trim());
        }

        // Sin comillas, "C:\Mi Programa\app.exe -x" es ambiguo: se prueba cada corte hasta que el archivo exista.
        for (var space = text.IndexOf(' '); space >= 0; space = text.IndexOf(' ', space + 1))
        {
            var candidate = Resolve(text[..space], exists);
            if (exists(candidate)) return (candidate, text[(space + 1)..].Trim());
        }
        var whole = Resolve(text, exists);
        if (exists(whole)) return (whole, "");

        // Nada existe: se corta después de la primera extensión de programa.
        foreach (var extension in (string[])[".exe", ".dll", ".sys", ".bat", ".cmd", ".com", ".scr"])
        {
            var index = text.IndexOf(extension + " ", StringComparison.OrdinalIgnoreCase);
            if (index > 0)
            {
                var cut = index + extension.Length;
                return (Resolve(text[..cut], exists), text[cut..].Trim());
            }
        }
        var first = text.IndexOf(' ');
        return Path.IsPathRooted(text) || first < 0
            ? (whole, "")
            : (Resolve(text[..first], exists), text[(first + 1)..].Trim());
    }

    private static string Resolve(string raw, Func<string, bool> exists)
    {
        var path = raw.Trim().Trim('"');
        if (path.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) path = Path.Combine(WindowsFolder, path[12..]);
        else if (path.StartsWith(@"system32\", StringComparison.OrdinalIgnoreCase)) path = Path.Combine(WindowsFolder, path);

        if (Path.IsPathFullyQualified(path))
            return !exists(path) && exists(path + ".exe") ? path + ".exe" : path;

        // Solo el nombre, como "rundll32.exe": Windows lo busca primero en sus carpetas.
        foreach (var folder in (string[])[SystemFolder, WindowsFolder, Path.Combine(SystemFolder, "WindowsPowerShell", "v1.0")])
        {
            foreach (var name in (string[])[path, path + ".exe"])
            {
                try
                {
                    var full = Path.Combine(folder, name);
                    if (exists(full)) return full;
                }
                catch (ArgumentException) { return path; }
            }
        }
        return path;
    }
}
