using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BusyGarden;

/// <summary>
/// Texts by their keys, from texts/ru.json and texts/en.json. The file is a part of each library: they do not know each other, and each has its own dictionaries.
/// The language of the process is the only common thing, BusyGarden.Wpf.Speech sets it.
/// </summary>
internal static partial class Tongue
{
    // Replaced as a whole: other threads may be reading.
    private static Dictionary<string, (string Russian, string English)> all = [];

    static Tongue() => Load(typeof(Tongue).Assembly);

    internal static CultureInfo Culture => CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture;
    internal static bool Russian => Culture.TwoLetterISOLanguageName == "ru";

    /// <summary>For names that lie in data/ in both languages.</summary>
    internal static string Of(string russian, string english) => Russian ? russian : english;

    // A forgotten key is seen on the screen, but the program goes on.
    internal static string Text(string key, params object[] values)
    {
        if (!all.TryGetValue(key, out var texts)) return key;
        var text = Of(texts.Russian, texts.English);
        return values.Length == 0 ? text : string.Format(Culture, text, values);
    }

    internal static void Load(Assembly home) => Load(Read(home, "texts/ru.json"), Read(home, "texts/en.json"));

    /// <summary>The languages must have the same keys and the same places for values.</summary>
    internal static void Load(string russian, string english)
    {
        var (ru, en) = (Parse(russian, "ru"), Parse(english, "en"));
        var alone = ru.Keys.Except(en.Keys).Concat(en.Keys.Except(ru.Keys)).ToArray();
        if (alone.Length > 0) throw new FormatException($"Only in one language: {string.Join(", ", alone)}");
        var fresh = new Dictionary<string, (string, string)>(all);
        foreach (var (key, text) in ru)
        {
            if (!Places(text).SetEquals(Places(en[key]))) throw new FormatException($"{key}: the languages have different {{0}}");
            fresh[key] = (text, en[key]);
        }
        all = fresh;
    }

    private static string Read(Assembly home, string name)
    {
        using var file = home.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"{home.GetName().Name}: no embedded {name}");
        return new StreamReader(file).ReadToEnd();
    }

    private static Dictionary<string, string> Parse(string json, string language) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json) is { } texts && texts.All(text => !string.IsNullOrWhiteSpace(text.Value))
            ? texts : throw new FormatException($"texts/{language}.json: an empty text");

    private static HashSet<string> Places(string text) => [.. Place().Matches(text).Select(match => match.Groups[1].Value)];

    [GeneratedRegex(@"\{(\d+)[^}]*\}")]
    private static partial Regex Place();
}
