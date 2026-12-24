using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Markup;
using Microsoft.Win32;

namespace BusyGarden.Wpf;

public enum LanguageChoice { System, Russian, English }

/// <summary>Russian or English for the whole program. Without a choice Theme.Attach takes the first language of the user in Windows.</summary>
public static class Speech
{
    private static bool chosen;

    public static LanguageChoice Choice { get; private set; }
    public static bool Russian => Tongue.Russian;
    internal static CultureInfo Culture => CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture;

    /// <summary>Texts written as {w:Text key} change at once; the rest is told by Changed or by a new window.</summary>
    public static void Choose(LanguageChoice choice)
    {
        (Choice, chosen) = (choice, true);
        var russian = choice == LanguageChoice.System ? IsRussian(First()) : choice == LanguageChoice.Russian;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(russian ? "ru-RU" : "en-US");
        Texts.Turn();
        Changed?.Invoke();
    }

    /// <summary>The language has changed: time to set again the texts that were set by code.</summary>
    public static event Action? Changed;

    /// <summary>The dictionaries of the program: texts/ru.json and texts/en.json, embedded under these names. Call before the first window.</summary>
    public static void Load(Assembly program) => Texts.Load(Read(program, "texts/ru.json"), Read(program, "texts/en.json"));

    /// <summary>A text by its key, with {0}, {1}… filled in: Speech.Text("update.version", version).</summary>
    public static string Text(string key, params object[] values) => Texts.Get(key, values);

    private static string Read(Assembly program, string name)
    {
        using var file = program.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"{program.GetName().Name}: no embedded {name}");
        return new StreamReader(file).ReadToEnd();
    }

    /// <summary>Both texts right in the code. The old way, only for programs that have no dictionaries yet: use Text.</summary>
    public static string Of(string russian, string english) => Tongue.Of(russian, english);

    internal static void EnsureChosen()
    {
        if (!chosen) Choose(LanguageChoice.System);
    }

    internal static bool IsRussian(string? tag) => tag?.Split('-')[0] is "ru" or "be";

    // An English Windows may belong to a Russian reader: the list of languages says more than the texts of Windows.
    private static string First() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\International\User Profile", "Languages", null) is string[] { Length: > 0 } list
            ? list[0] : CultureInfo.InstalledUICulture.Name;
}

/// <summary>The old way in XAML: Text="{w:Say 'Проверить', 'Check'}".</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class SayExtension(string russian, string english) : MarkupExtension
{
    [ConstructorArgument("russian")] public string Russian { get; } = russian;
    [ConstructorArgument("english")] public string English { get; } = english;
    public override object ProvideValue(IServiceProvider serviceProvider) => Tongue.Of(Russian, English);
}
