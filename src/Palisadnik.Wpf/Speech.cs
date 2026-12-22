using System.Globalization;
using System.Windows.Markup;
using Microsoft.Win32;

namespace Palisadnik.Wpf;

public enum LanguageChoice { System, Russian, English }

/// <summary>Russian or English for the whole program. Without a choice Theme.Attach takes the first language of the user in Windows.</summary>
public static class Speech
{
    private static bool chosen;

    public static LanguageChoice Choice { get; private set; }
    public static bool Russian => Tongue.Russian;
    internal static CultureInfo Culture => CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture;

    /// <summary>Call before the first window. Windows that are already open keep their language.</summary>
    public static void Choose(LanguageChoice choice)
    {
        (Choice, chosen) = (choice, true);
        var russian = choice == LanguageChoice.System ? IsRussian(First()) : choice == LanguageChoice.Russian;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(russian ? "ru-RU" : "en-US");
    }

    /// <summary>A text of the program in both languages: Speech.Of("Проверить", "Check").</summary>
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

/// <summary>The same in XAML: Text="{w:Say 'Проверить', 'Check'}".</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class SayExtension(string russian, string english) : MarkupExtension
{
    [ConstructorArgument("russian")] public string Russian { get; } = russian;
    [ConstructorArgument("english")] public string English { get; } = english;
    public override object ProvideValue(IServiceProvider serviceProvider) => Tongue.Of(Russian, English);
}
