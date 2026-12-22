using System.Globalization;
using System.Runtime.CompilerServices;

namespace Palisadnik.Tests;

internal static class RussianByDefault
{
    // The tests read Russian texts, and GitHub runs them on an English Windows.
    [ModuleInitializer]
    internal static void Set() => CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
}
