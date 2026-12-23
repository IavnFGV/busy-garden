using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using BusyGarden.Motion.Data;
using Palette = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Wpf;

public enum ThemeChoice { System, Light, Dark }

/// <summary>
/// Colors, fonts and styles of one program. The numbers come from data/, the program gives the id of its pair.
/// High contrast of Windows wins over the choice of the user.
/// </summary>
public sealed class Theme
{
    private const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private readonly ResourceDictionary target;
    private ResourceDictionary? colors;
    private (bool Dark, bool Contrast, string Pair)? shown;
    private (Color, Color, Color)? icon;

    public static Theme? Current { get; private set; }

    public ColorPair Pair { get; private set; }
    public ThemeChoice Choice { get; private set; }

    /// <summary>The flower of the program: every icon turns into it.</summary>
    public Flower Flower { get; }
    public bool Dark { get; private set; }
    public bool Contrast { get; private set; }

    /// <summary>The windows have new colors.</summary>
    public event Action? Changed;

    /// <summary>The picture for the taskbar and the clock has new colors. They follow the taskbar and not the windows.</summary>
    public event Action? IconChanged;

    /// <summary>Call once in Application.OnStartup, before the first window. Resources of the program itself win.</summary>
    /// <param name="flower">Id from data/flowers.</param>
    /// <param name="pair">Id of the colors the user has chosen, see PairPicker; without it those of the flower.</param>
    public static Theme Attach(Application app, string flower, string? pair = null, ThemeChoice choice = ThemeChoice.System)
    {
        Speech.EnsureChosen();
        Animations.EnsureInitialized();
        if (Current != null) throw new InvalidOperationException("The theme is already attached.");
        var theme = Current = new Theme(app.Resources, Flower.Get(flower), pair, choice);
        // SystemEvents is static and tells it on its own thread.
        SystemEvents.UserPreferenceChanged += (_, _) => app.Dispatcher.BeginInvoke(theme.Refresh);
        return theme;
    }

    internal Theme(ResourceDictionary target, Flower flower, string? pair, ThemeChoice choice)
    {
        (this.target, Flower, Pair, Choice) = (target, flower, Palette.Current.Pair(pair ?? flower.Pair ?? flower.Id), choice);
        target.MergedDictionaries.Insert(0, Fonts.Resources());
        target.MergedDictionaries.Insert(1, new ResourceDictionary { Source = Fonts.Library("Themes/Styles.xaml") });
        Refresh();
    }

    public void Choose(ThemeChoice choice)
    {
        Choice = choice;
        Refresh();
    }

    public void ChoosePair(string id)
    {
        Pair = Palette.Current.Pair(id);
        Refresh();
    }

    public static bool TaskbarDark => Registry.GetValue(Personalize, "SystemUsesLightTheme", 0) is not 1; // Before this setting the taskbar was dark.

    /// <summary>Colors of the program's sign on the taskbar: both ends of its rays and the hero.</summary>
    public (Color First, Color Second, Color Hero) IconColors
    {
        get
        {
            if (SystemParameters.HighContrast) return (SystemColors.WindowTextColor, SystemColors.WindowTextColor, SystemColors.WindowTextColor);
            var (first, second) = TaskbarDark ? (Pair.Icon.First, Pair.Icon.Second) : Pair.Sign(dark: false);
            return (Color(first), Color(second), Color((TaskbarDark ? Flower.HeroColor?.Icon : Flower.HeroColor?.Light) ?? second));
        }
    }

    public static Color Color(Rgba color) => System.Windows.Media.Color.FromArgb(color.A, color.R, color.G, color.B);

    /// <summary>Brushes of a pair in one theme by their names, for a preview that differs from the theme of the program.</summary>
    /// <param name="flower">Whose hero to color; without it the hero has the color of the rays.</param>
    public static ResourceDictionary Colors(ColorPair pair, bool dark, Flower? flower = null)
    {
        var (common, own) = (dark ? Palette.Current.Themes.Dark : Palette.Current.Themes.Light, pair.In(dark));
        return Brushes(
            ("Surface", common.Surface), ("Raised", common.Raised), ("Ink", common.Ink), ("Muted", common.Muted), ("Line", common.Line),
            ("Record", common.Record), ("Warning", common.Warning), ("WarningTint", common.WarningTint),
            ("Accent", own.Accent), ("OnAccent", own.OnAccent), ("Tint", own.Tint), ("Others", own.Others),
            ("AccentText", own.AccentText), ("Hero", flower?.HeroColor?.In(dark) ?? own.Accent),
            ("SignFirst", pair.Sign(dark).First), ("SignSecond", pair.Sign(dark).Second));
    }

    /// <summary>Colors the user has chosen in Windows.</summary>
    internal static ResourceDictionary ContrastColors()
    {
        var (back, text, link) = (SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.HotTrackColor);
        var brushes = new ResourceDictionary();
        foreach (var name in new[] { "Surface", "Raised", "Tint", "WarningTint" }) brushes[name] = Solid(back);
        foreach (var name in new[] { "Ink", "Muted", "Warning", "Hero" }) brushes[name] = Solid(text);
        foreach (var name in new[] { "Record", "Others", "AccentText" }) brushes[name] = Solid(link);
        foreach (var name in new[] { "SignFirst", "SignSecond" }) brushes[name] = Solid(text);
        brushes["Accent"] = Solid(SystemColors.HighlightColor);
        brushes["OnAccent"] = Solid(SystemColors.HighlightTextColor);
        brushes["Line"] = Solid(System.Windows.Media.Color.FromArgb(0x70, text.R, text.G, text.B)); // Also lies under the text of a chosen line.
        return brushes;
    }

    private void Refresh()
    {
        Contrast = SystemParameters.HighContrast;
        Dark = Contrast ? IsDark(SystemColors.WindowColor)
            : Choice == ThemeChoice.System ? Registry.GetValue(Personalize, "AppsUseLightTheme", 1) is 0 : Choice == ThemeChoice.Dark;
        var now = (Dark, Contrast, Pair.Id);
        if (Contrast || shown != now) // The colors of high contrast may change by themselves.
        {
            shown = now;
            var fresh = Contrast ? ContrastColors() : Colors(Pair, Dark, Flower);
            var old = colors;
            Put(old != null && !Contrast && Animations.Allowed ? Flow(old, fresh) : fresh);
            Changed?.Invoke();
        }
        if (icon == IconColors) return;
        icon = IconColors;
        IconChanged?.Invoke();
    }

    private void Put(ResourceDictionary fresh)
    {
        var at = colors == null ? -1 : target.MergedDictionaries.IndexOf(colors);
        if (at < 0) target.MergedDictionaries.Insert(0, fresh);
        else target.MergedDictionaries[at] = fresh;
        colors = fresh;
    }

    // The table CL: every color goes from what is seen now to the new one. At the end calm brushes take their places.
    private ResourceDictionary Flow(ResourceDictionary old, ResourceDictionary fresh)
    {
        var (flowing, timing) = (new ResourceDictionary(), Moves.Of("CL", "colors.changed"));
        foreach (string name in fresh.Keys)
        {
            var (from, to) = (((SolidColorBrush)old[name]).Color, ((SolidColorBrush)fresh[name]).Color);
            var brush = new SolidColorBrush(from); // Until the first frame this is what is seen.
            var move = new ColorAnimation(from, to, TimeSpan.FromSeconds(timing.Seconds)) { EasingFunction = Moves.EaseOf("CL", "colors.changed") };
            if (name == "Ink") move.Completed += (_, _) => { if (colors == flowing) Put(fresh); };
            brush.BeginAnimation(SolidColorBrush.ColorProperty, move);
            flowing[name] = brush;
        }
        return flowing;
    }

    private static ResourceDictionary Brushes(params (string Name, Rgba Color)[] colors)
    {
        var brushes = new ResourceDictionary();
        foreach (var (name, color) in colors) brushes[name] = Solid(Color(color));
        return brushes;
    }

    private static bool IsDark(Color color) => 0.299 * color.R + 0.587 * color.G + 0.114 * color.B < 128;

    private static SolidColorBrush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
