using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;
using BusyGarden.Motion.Data;
using Palette = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Wpf.Tests;

public class ThemeTests
{
    private static readonly string[] Names =
        ["Surface", "Raised", "Ink", "Muted", "Line", "Record", "SignFirst", "SignSecond", "Warning", "WarningTint", "Accent", "OnAccent", "Tint", "Others", "AccentText", "Hero"];

    [Fact]
    public void EveryPairHasAllColorsInBothThemesAndInHighContrast() => Ui.Run(() =>
    {
        var all = Palette.Current.Pairs.SelectMany(pair => new[] { Theme.Colors(pair, false), Theme.Colors(pair, true) }).Append(Theme.ContrastColors());
        foreach (var colors in all)
        {
            Assert.Equal(Names.Order(), colors.Keys.Cast<string>().Order());
            Assert.All(colors.Values.Cast<SolidColorBrush>(), brush => Assert.True(brush.IsFrozen));
        }
    });

    [Fact]
    public void HeroKeepsItsColorWithAnyPair() => Ui.Run(() =>
    {
        if (SystemParameters.HighContrast) return;
        var iris = Flower.Get("iris");
        foreach (var pair in Palette.Current.Pairs)
        {
            var theme = new Theme(new ResourceDictionary(), iris, pair.Id, ThemeChoice.Dark);
            Assert.Equal(Theme.Color(Theme.TaskbarDark ? iris.HeroColor!.Icon : iris.HeroColor!.Light), theme.IconColors.Hero);
            Assert.Equal(Theme.Color(iris.HeroColor!.Light), ((SolidColorBrush)Theme.Colors(pair, false, iris)["Hero"]).Color);
        }
        Assert.Equal("iris", new Theme(new ResourceDictionary(), iris, null, ThemeChoice.Dark).Pair.Id);
    });

    [Fact]
    public void PickerChangesTheThemeAndFollowsIt() => Ui.Run(() =>
    {
        var theme = Theme.Current!;
        var picker = new PairPicker();
        var window = Ui.Hidden(new Window { Content = picker });
        string? told = null;
        picker.Chosen += id => told = id;
        RadioButton Choice(string id) => ((WrapPanel)picker.Content).Children.Cast<RadioButton>().Single(button => ((ColorPair)button.Tag).Id == id);
        try
        {
            Assert.True(Choice("ink").IsChecked);
            Choice("berry").IsChecked = true;
            Assert.Equal(("berry", "berry"), (theme.Pair.Id, told));
            theme.ChoosePair("sea");
            Assert.True(Choice("sea").IsChecked);
            Assert.Equal(("sea", "berry"), (picker.Selected, told)); // Only the user's choice is told.

            picker = new PairPicker("iris") { ChangesTheme = false };
            window.Content = picker;
            window.UpdateLayout();
            Assert.True(Choice("iris").IsChecked);
            Choice("old").IsChecked = true;
            Assert.Equal(("old", "sea"), (picker.Selected, theme.Pair.Id));
        }
        finally
        {
            window.Close();
            theme.ChoosePair("ink");
        }
    });

    [Fact]
    public void ColorsChangeInAnOpenWindow() => Ui.Run(() =>
    {
        if (SystemParameters.HighContrast) return; // Then Windows chooses.
        var theme = Theme.Current!;
        var window = Ui.Hidden(new BusyGardenWindow());
        Color Now(string name) => ((SolidColorBrush)window.FindResource(name)).Color;
        var user = Animations.User;
        Animations.User = false; // Another test may wait for its frames just now, and the colors would flow.
        try
        {
            Assert.Equal(Theme.Color(Palette.Current.Themes.Light.Ink), ((SolidColorBrush)window.Foreground).Color);
            theme.Choose(ThemeChoice.Dark);
            Assert.Equal(Theme.Color(Palette.Current.Themes.Dark.Ink), ((SolidColorBrush)window.Foreground).Color);
            theme.ChoosePair("iris");
            Assert.Equal(Theme.Color(Palette.Current.Pair("iris").Dark.Accent), Now("Accent"));
        }
        finally
        {
            theme.ChoosePair("ink");
            theme.Choose(ThemeChoice.Light);
            window.Close();
            Animations.User = user;
        }
        Assert.Equal(Now("Accent"), Now("Hero")); // A pair without a color of the hero gives it the color of the rays.
    });

    [Fact]
    public void StylesFindEverythingTheyAskFor() => Ui.Run(() =>
    {
        var asked = Xaml().SelectMany(file => Regex.Matches(file.Text, @"\{(?:Dynamic|Static)Resource (\w+)\}").Select(match => match.Groups[1].Value)).Distinct();
        Assert.All(asked, name => Assert.True(Application.Current.TryFindResource(name) != null, $"нет ресурса {name}"));
    });

    [Fact]
    public void ColorsAndSizesAreTakenByName()
    {
        foreach (var (name, text) in Xaml())
        {
            Assert.False(Regex.IsMatch(text, "\"#[0-9A-Fa-f]{6}"), $"{name}: цвет числом");
            Assert.False(Regex.IsMatch(text, "FontSize=\"\\d|Property=\"FontSize\" Value=\"\\d|Segoe|Consolas"), $"{name}: шрифт или размер мимо data/type.json");
        }
    }

    [Fact]
    public void NoTextIsSmallerThanThirteen() => Ui.Run(() =>
    {
        foreach (var name in new[] { "PageSize", "SectionSize", "TextSize", "NoteSize" })
            Assert.True((double)Application.Current.FindResource(name) >= 13, name);
    });

    [Theory]
    [InlineData("regular")]
    [InlineData("semibold")]
    public void OnestComesFromTheLibrary(string weight) => Ui.Run(() =>
    {
        var face = new Typeface(Fonts.Text, FontStyles.Normal, Fonts.Weight(weight), FontStretches.Normal);
        Assert.True(face.TryGetGlyphTypeface(out var glyphs));
        Assert.Contains("Onest", glyphs.FamilyNames.Values);
        Assert.Equal(Fonts.Weight(weight), glyphs.Weight);
        Assert.All("Яё«»–", letter => Assert.True(glyphs.CharacterToGlyphMap.ContainsKey(letter)));
    });

    [Fact]
    public void NamesHaveTheirOwnLetters() => Ui.Run(() =>
    {
        var weight = Fonts.Weight(TypeScale.Current.Wordmark.Weight);
        var face = new Typeface(Fonts.Name, FontStyles.Normal, weight, FontStretches.Normal);
        Assert.True(face.TryGetGlyphTypeface(out var glyphs));
        Assert.Contains("Busy Garden Petal", glyphs.FamilyNames.Values);
        Assert.Equal(weight, glyphs.Weight);
        Assert.Equal(StyleSimulations.None, glyphs.StyleSimulations);
        Assert.Equal(Fonts.Text.Baseline, Fonts.Name.Baseline, 3); // Or the name stands lower than its flower.
        Assert.Equal(Fonts.Text.LineSpacing, Fonts.Name.LineSpacing, 3);
        var letters = Enumerable.Range('А', 64).Concat(Enumerable.Range('A', 26)).Concat(Enumerable.Range('a', 26)).Concat(Enumerable.Range('0', 10)).Concat("Ёё «»–".Select(letter => (int)letter));
        Assert.All(letters, letter => Assert.True(glyphs.CharacterToGlyphMap.ContainsKey(letter), $"нет буквы {(char)letter}"));
    });

    [Fact]
    public void NumbersKeepTheirWidth() => Ui.Run(() =>
    {
        double Width(string text)
        {
            var block = new TextBlock { Text = text, FontFamily = Fonts.Text, FontSize = 15, Style = (Style)Application.Current.FindResource("NumberText") };
            block.Measure(new Size(1000, 1000));
            return block.DesiredSize.Width;
        }
        Assert.Equal(Width("00:00:00"), Width("11:11:11"), 3);
    });

    [Fact]
    public void LicenceComesWithTheFont() => Ui.Run(() => Assert.Contains("SIL OPEN FONT LICENSE", Fonts.License(), StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<(string Name, string Text)> Xaml([CallerFilePath] string here = "") =>
        Directory.EnumerateFiles(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src", "BusyGarden.Wpf"), "*.xaml", SearchOption.AllDirectories)
            .Where(file => !file.Contains(@"\obj\")).Select(file => (Path.GetFileName(file), File.ReadAllText(file)));
}
