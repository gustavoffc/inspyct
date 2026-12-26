using System.Text.Json;
using System.Text.Json.Serialization;

namespace Inspyct.Core;

public enum ThemeChoice { System, Light, Dark }

public sealed record Settings(string Language = "en", ThemeChoice Theme = ThemeChoice.System, bool WelcomeSeen = false);

/// <summary>Un cambio hecho por la app, con lo necesario para deshacerlo.</summary>
public sealed record Change(string Id, DateTime When, FixRequest Request, string Before, string TitleKey, string[] TitleArgs, string Check, bool Undone = false);

/// <summary>Lo poco que la app recuerda, en la carpeta de la persona. Nada de esto sale de la computadora.</summary>
public sealed class Store
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    private readonly string _folder;

    public Store(string? folder = null)
    {
        _folder = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "inSPYct");
        Settings = Load<Settings>("settings.json") ?? new Settings();
        Known = Load<Dictionary<string, string>>("known.json") ?? [];
        Changes = Load<List<Change>>("changes.json") ?? [];
        if (!Texts.Languages.Contains(Settings.Language)) Settings = Settings with { Language = "en" };
    }

    public Settings Settings { get; private set; }
    /// <summary>"I know about it": resultado y huella de lo que se vio en ese momento.</summary>
    public Dictionary<string, string> Known { get; }
    public List<Change> Changes { get; }

    public void Save(Settings settings) { Settings = settings; Write("settings.json", settings); }

    public void Acknowledge(Finding finding, bool known)
    {
        if (known) Known[finding.Id] = finding.Fingerprint; else Known.Remove(finding.Id);
        Write("known.json", Known);
    }

    public void Add(Change change) { Changes.Insert(0, change); Write("changes.json", Changes); }

    public void MarkUndone(string id)
    {
        var index = Changes.FindIndex(c => c.Id == id);
        if (index >= 0) Changes[index] = Changes[index] with { Undone = true };
        Write("changes.json", Changes);
    }

    /// <summary>Lo reconocido por la persona pasa a "bien", salvo que haya cambiado desde entonces.</summary>
    public Finding Apply(Finding finding) =>
        finding.Status is Status.Fix or Status.Look && Known.TryGetValue(finding.Id, out var print) && print == finding.Fingerprint
            ? finding with { Status = Status.Good, Acknowledged = true } : finding;

    private T? Load<T>(string name) where T : class
    {
        try
        {
            var path = Path.Combine(_folder, name);
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return null; } // Archivo dañado: se empieza de cero.
    }

    private void Write<T>(string name, T value)
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path + ".new", JsonSerializer.Serialize(value, Options));
        File.Move(path + ".new", path, true);
    }
}
