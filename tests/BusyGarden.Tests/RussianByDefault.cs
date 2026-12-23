using System.Globalization;
using System.Runtime.CompilerServices;

namespace BusyGarden.Tests;

internal static class RussianByDefault
{
    // The tests read Russian texts, and GitHub runs them on an English Windows.
    [ModuleInitializer]
    internal static void Set() => CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
}
