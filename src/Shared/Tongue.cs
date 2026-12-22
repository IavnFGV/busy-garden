using System.Globalization;

namespace Palisadnik;

/// <summary>
/// Both languages of a text side by side, so that none is ever forgotten. The file is a part of each library: they do not know each other.
/// The language of the process is the only common thing, Palisadnik.Wpf.Speech sets it.
/// </summary>
internal static class Tongue
{
    internal static bool Russian => (CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName == "ru";
    internal static string Of(string russian, string english) => Russian ? russian : english;
}
