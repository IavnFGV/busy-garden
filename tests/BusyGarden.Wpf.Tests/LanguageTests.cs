using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Markup;
using BusyGarden.Motion.Data;
using BusyGarden.Support;
using BusyGarden.Wpf.Pages;
using Xunit;

namespace BusyGarden.Wpf.Tests;

[Collection("Animations")] // It reads the switch that they turn.
public sealed class LanguageTests
{
    [Theory]
    [InlineData("ru", true)]
    [InlineData("ru-RU", true)]
    [InlineData("be-BY", true)]
    [InlineData("en-US", false)]
    [InlineData("rup", false)]
    [InlineData(null, false)]
    public void FirstLanguageOfTheUserDecides(string? tag, bool russian) => Assert.Equal(russian, Speech.IsRussian(tag));

    [Fact]
    public void NewWindowsSpeakTheChosenLanguage() => Ui.Run(() =>
    {
        try
        {
            Assert.Equal("Ирис · Деловой сад. Версия 1.2.0, сборка 3", About("Ирис").VersionText.Text);
            Assert.Equal("Почему «Ирис»", About("Ирис").StoryTitle.Text);
            Speech.Choose(LanguageChoice.English);
            var about = About("Iris");
            Assert.Equal("Busy Iris. Version 1.2.0, build 3", about.VersionText.Text);
            Assert.Equal("Why Busy Iris", about.StoryTitle.Text);
            Assert.StartsWith("Busy Garden", about.FamilyText.Text);
            Assert.Equal("Busy Iris", about.NameText.Text);
            Assert.Equal("1.5 GB", UpdatePage.Size(1_500_000_000));
            Assert.Equal("Settings", Icons.Get("settings").Title);
            Assert.Equal("Animation is off in settings.", BusyGarden.Motion.RayMotion.Current.Reason);
        }
        finally { Speech.Choose(LanguageChoice.Russian); }
    });

    [Fact]
    public void TextsComeFromDictionariesAndFollowTheLanguage() => Ui.Run(() =>
    {
        Tongue.Load("""{ "test.check": "Проверить", "test.version": "Версия {0}, {1:0.0}" }""", """{ "test.check": "Check", "test.version": "Version {0}, {1:0.0}" }""");
        var words = (TextBlock)XamlReader.Parse("""
            <TextBlock xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:w="clr-namespace:BusyGarden.Wpf;assembly=BusyGarden.Wpf" Text="{w:Text test.check}"/>
            """);
        var changed = 0;
        void Count() => changed++;
        Speech.Changed += Count;
        try
        {
            Assert.Equal("Проверить", words.Text);
            Assert.Equal("Версия 2, 1,5", Speech.Text("test.version", 2, 1.5));
            Speech.Choose(LanguageChoice.English);
            Assert.Equal("Check", words.Text); // The same window, not a new one.
            Assert.Equal("Version 2, 1.5", Speech.Text("test.version", 2, 1.5));
            Assert.Equal(1, changed);
            Assert.Equal("test.forgotten", Speech.Text("test.forgotten"));
        }
        finally { Speech.Changed -= Count; Speech.Choose(LanguageChoice.Russian); }
    });

    [Fact]
    public async Task OpenPagesFollowTheLanguage() => await Ui.Run(async () =>
    {
        var app = new AppInfo("sample", "example/sample", "Sample", Path.Combine(Path.GetTempPath(), "busy-garden-wpf-tests"), new BuildVersion(1, 2, 0, 3), null);
        var (update, feedback, about) = (new UpdatePage(), new FeedbackPage(), About("Ирис"));
        update.Connect(new UpdateSource(app, new UpdateChecker(app)));
        feedback.Connect(new Feedback(app, new Journal(app)), "Журнал.");
        var pairs = new PairPicker();
        var window = Ui.Hidden(new BusyGardenWindow { Content = new StackPanel { Children = { update, feedback, about, pairs } } });
        var close = (Button)window.Template.FindName("PART_Close", window);
        string First() => AutomationProperties.GetName((RadioButton)((WrapPanel)pairs.Content).Children[0]);
        var russian = First();
        try
        {
            await Ui.Settle();
            Assert.Equal("Проверяем…", update.StateText.Text);
            Assert.Equal("Проверить ещё раз", update.CheckButton.Content);
            Speech.Choose(LanguageChoice.English);
            Assert.Equal("Checking…", update.StateText.Text);
            Assert.Equal("Check again", update.CheckButton.Content);
            Assert.Equal("Save to a file", feedback.SendButton.Content);
            Assert.StartsWith("This message", feedback.ContentsText.Text);
            Assert.StartsWith("Why", about.StoryTitle.Text);
            Assert.Equal(("Close, Esc", "Close the window"), ((string)close.ToolTip, AutomationProperties.GetName(close)));
            Assert.NotEqual(russian, First());
        }
        finally { Speech.Choose(LanguageChoice.Russian); window.Close(); }
    });

    /// <summary>The frame of the keyboard is drawn in the layer above a button. No focus is taken here: a test must not catch the keys of a person.</summary>
    [Fact]
    public async Task FrameOfTheKeyboardHasRoom() => await Ui.Run(async () =>
    {
        var app = new AppInfo("sample", "example/sample", "Sample", Path.Combine(Path.GetTempPath(), "busy-garden-wpf-tests"), new BuildVersion(1, 2, 0, 3), null);
        var (feedback, about) = (new FeedbackPage(), new AboutPage());
        feedback.Connect(new Feedback(app, new Journal(app)), "Журнал.");
        about.Connect(new AboutInfo("Ирис", "Дело.", app.Version, "Легенда.") { Links = [("Код", new Uri("https://example.com"))] }, new FlowerSign());
        var pages = new UniformGrid { Rows = 1, Margin = new Thickness(20), Children = { feedback, about } };
        var window = Ui.Hidden(new BusyGardenWindow { Width = 1200, Height = 700, CanHide = true, Content = pages });
        try
        {
            await Ui.Settle();
            Button[] buttons = [(Button)window.Template.FindName("PART_Close", window), (Button)window.Template.FindName("PART_Hide", window), feedback.AttachButton, about.LinkList.Children.OfType<Button>().First()];
            foreach (var button in buttons)
            {
                var layer = AdornerLayer.GetAdornerLayer(button);
                Assert.NotNull(layer);
                var place = button.TransformToVisual(layer).TransformBounds(new Rect(button.RenderSize));
                Assert.True(place.Width > 0 && new Rect(layer.RenderSize).Contains(place), $"{AutomationProperties.GetName(button)} {button.Content}: {place} in {layer.RenderSize}");
            }
        }
        finally { window.Close(); }
    });

    /// <summary>The frame must differ from what it lies on: at the main button it is not Accent on Accent.</summary>
    [Fact]
    public void FrameOfTheKeyboardIsSeenOnTheMainButton() => Ui.Run(() =>
    {
        var button = new Button { Content = "Отправить" };
        button.SetResourceReference(FrameworkElement.StyleProperty, "Primary");
        var window = Ui.Hidden(new BusyGardenWindow { Width = 500, Height = 400, Content = button });
        try
        {
            // WPF puts this style on a Control over the button; the test does the same without the focus.
            var frame = new Control { Style = button.FocusVisualStyle };
            window.Content = frame;
            window.UpdateLayout();
            var line = Assert.IsType<Border>(System.Windows.Media.VisualTreeHelper.GetChild(frame, 0));
            Assert.Equal(window.FindResource("OnAccent").ToString(), line.BorderBrush.ToString());
            Assert.NotEqual(window.FindResource("Accent").ToString(), line.BorderBrush.ToString());
        }
        finally { window.Close(); }
    });

    /// <summary>Every key of the code is in the dictionaries, none is left over, and no phrase has stayed in the code.</summary>
    [Theory]
    [InlineData("src/BusyGarden.Motion")]
    [InlineData("src/BusyGarden.Support")]
    [InlineData("src/BusyGarden.Wpf")]
    [InlineData("gallery/BusyGarden.Gallery")]
    public void CodeAndDictionariesAgree(string part)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "BusyGarden.sln"))) folder = folder.Parent!;
        var home = Path.Combine(folder.FullName, part);
        var code = string.Join("\n", Directory.EnumerateFiles(home, "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".xaml" && !Regex.IsMatch(file, @"[\\/](bin|obj)[\\/]") && Path.GetFileName(file) != "Speech.cs").Select(File.ReadAllText));
        Assert.DoesNotMatch(@"\{\w+:Say |(Speech|Tongue)\.Of\((?!Name, )", code);
        var used = Regex.Matches(code, @"\b(?:Speech|Tongue)\.Text\(""([^""]+)""|\{\w+:Text ([\w.-]+)\}").Select(match => match.Groups[1].Value + match.Groups[2].Value).Where(key => key != "update.check").Distinct().Order();
        var known = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(home, "texts", "ru.json")))!.Keys;
        Assert.Equal(known.Order(), used);
        Assert.All(known, key => Assert.Equal(part.StartsWith("src"), key.StartsWith("garden."))); // The keys of a program never meet ours.
    }

    [Theory]
    [InlineData("""{ "a": "Да", "b": "Нет" }""", """{ "a": "Yes" }""")]
    [InlineData("""{ "a": "Записей: {0}" }""", """{ "a": "Records" }""")]
    [InlineData("""{ "a": "Да" }""", """{ "a": "" }""")]
    public void ForgottenTranslationIsRefused(string russian, string english) => Assert.Throws<FormatException>(() => Tongue.Load(russian, english));

    private static AboutPage About(string name)
    {
        var page = new AboutPage();
        page.Connect(new AboutInfo(name, "", new BuildVersion(1, 2, 0, 3), "story"));
        return page;
    }
}
