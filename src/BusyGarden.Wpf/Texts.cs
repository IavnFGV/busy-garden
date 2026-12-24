using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace BusyGarden.Wpf;

/// <summary>The dictionaries behind Speech.Text and {w:Text}. The languages must have the same keys and the same places for values.</summary>
internal sealed partial class Texts : INotifyPropertyChanged
{
    private static readonly Dictionary<string, (string Russian, string English)> all = [];
    internal static Texts Current { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    public string this[string key] => Get(key);

    internal static void Load(string russian, string english)
    {
        var (ru, en) = (Parse(russian, "ru"), Parse(english, "en"));
        var alone = ru.Keys.Except(en.Keys).Concat(en.Keys.Except(ru.Keys)).ToArray();
        if (alone.Length > 0) throw new FormatException($"Only in one language: {string.Join(", ", alone)}");
        foreach (var (key, text) in ru)
        {
            if (!Places(text).SetEquals(Places(en[key]))) throw new FormatException($"{key}: the languages have different {{0}}");
            all[key] = (text, en[key]);
        }
        Turn();
    }

    // A forgotten key is seen on the screen, but the program goes on.
    internal static string Get(string key, params object[] values)
    {
        if (!all.TryGetValue(key, out var texts)) return key;
        var text = Speech.Russian ? texts.Russian : texts.English;
        return values.Length == 0 ? text : string.Format(Speech.Culture, text, values);
    }

    internal static void Turn() => Current.PropertyChanged?.Invoke(Current, new(Binding.IndexerName));

    private static Dictionary<string, string> Parse(string json, string language) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json) is { } texts && texts.All(text => !string.IsNullOrWhiteSpace(text.Value))
            ? texts : throw new FormatException($"texts/{language}.json: an empty text");

    private static HashSet<string> Places(string text) => [.. Place().Matches(text).Select(match => match.Groups[1].Value)];

    [GeneratedRegex(@"\{(\d+)[^}]*\}")]
    private static partial Regex Place();
}

/// <summary>A text by its key: Content="{w:Text update.check}". It changes together with the language, also in an open window.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TextExtension(string key) : MarkupExtension
{
    [ConstructorArgument("key")] public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        serviceProvider.GetService(typeof(IProvideValueTarget)) is IProvideValueTarget { TargetProperty: DependencyProperty }
            ? new Binding($"[{Key}]") { Source = Texts.Current, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider)
            : Texts.Get(Key);
}
