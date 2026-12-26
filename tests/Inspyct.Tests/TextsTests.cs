using System.Text.RegularExpressions;
using Inspyct.Core;

namespace Inspyct.Tests;

public partial class TextsTests
{
    [GeneratedRegex(@"\{\d+\}")] private static partial Regex Holes();

    [Fact]
    public void Both_languages_have_the_same_keys() =>
        Assert.Equal(Texts.Table("en").Keys.Order(), Texts.Table("es").Keys.Order());

    [Fact]
    public void Both_languages_use_only_data_that_exists()
    {
        // El español puede ordenar distinto, pero no inventar un dato que el inglés no tiene en el título ni en la explicación.
        foreach (var key in Texts.Table("en").Keys.Where(k => k.EndsWith(".t") || k.EndsWith(".d")))
        {
            var root = key[..^2];
            var english = Used("en", root);
            Assert.True(Used("es", root).SetEquals(english), key);
        }
        foreach (var key in Texts.Table("en").Keys.Where(k => !k.EndsWith(".t") && !k.EndsWith(".d")))
            Assert.True(Set("en", key).SetEquals(Set("es", key)), key);

        static HashSet<string> Set(string language, string key) => [.. Holes().Matches(Texts.Table(language)[key]).Select(m => m.Value)];
        static HashSet<string> Used(string language, string root) => [.. Set(language, root + ".t"), .. Set(language, root + ".d")];
    }

    [Fact]
    public void Every_fixed_option_has_its_text()
    {
        var missing = Enum.GetNames<Area>().Select(n => $"area.{n}")
            .Concat(Enum.GetNames<Status>().SelectMany(n => new[] { $"status.{n}", $"count.{n}" }))
            .Concat(Enum.GetNames<OpenTarget>().Select(n => $"open.{n}"))
            .Concat(Enum.GetNames<FixKind>().SelectMany(n => new[] { $"fix.{n}", $"do.{n}" }))
            .Concat(Enum.GetNames<TimelineKind>().Select(n => $"kind.{n}"))
            .Concat(Enum.GetNames<ThemeChoice>().Select(n => $"theme.{n}"))
            .Concat(Checker.All.Select(c => $"check.{c.Id}"))
            .Where(k => !Texts.Table("en").ContainsKey(k)).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Never_promises_safety()
    {
        foreach (var text in Texts.Languages.SelectMany(l => Texts.Table(l).Values))
            Assert.DoesNotMatch(@"(?i)you('re| are) safe|100 ?%|estás a salvo|totalmente segur", text);
    }

    [Fact]
    public void Dates_and_nested_texts_follow_the_language()
    {
        var text = new Text("remote.signins.none.d", new DateTime(2026, 1, 31));
        Assert.Contains("1/31/2026", Texts.Get("en", text));
        Assert.Contains("31/1/2026", Texts.Get("es", text));
        Assert.Contains("redes públicas", Texts.Get("es", new Text("protection.firewall.off.t", new Text("firewall.profile.4"))));
    }
}
