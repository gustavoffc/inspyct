using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using Inspyct.Core;

namespace Inspyct.App;

/// <summary>Idioma en uso. Al cambiarlo, todo lo que está en pantalla se vuelve a escribir.</summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Current { get; } = new();
    private string _language = "en";

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Changed;

    public string Language
    {
        get => _language;
        set
        {
            if (_language == value) return;
            _language = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
            Changed?.Invoke();
        }
    }

    public string this[string key] => Texts.Get(_language, key);
    public static string Get(string key, params object[] args) => Texts.Get(Current._language, key, args);
    public static string Get(Text text) => Texts.Get(Current._language, text);

    /// <summary>"4 min 10 s", igual en los dos idiomas.</summary>
    public static string Duration(TimeSpan time) =>
        time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min" : time.TotalMinutes >= 1 ? $"{time.Minutes} min {time.Seconds} s" : $"{Math.Max(1, time.Seconds)} s";
}

/// <summary>En XAML: Text="{app:T home.title}".</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider provider) =>
        new Binding($"[{key}]") { Source = Loc.Current, Mode = BindingMode.OneWay }.ProvideValue(provider);
}
