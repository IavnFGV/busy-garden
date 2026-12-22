using System.Windows;
using Palisadnik.Motion.Data;
using Palisadnik.Support;
using Palisadnik.Wpf.Pages;
using Xunit;

namespace Palisadnik.Wpf.Tests;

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
            Assert.Equal("Ирис · Палисадник. Версия 1.2.0, сборка 3", About("Ирис").VersionText.Text);
            Assert.Equal("Почему «Ирис»", About("Ирис").StoryTitle.Text);
            Speech.Choose(LanguageChoice.English);
            var about = About("Iris");
            Assert.Equal("Pocket Iris. Version 1.2.0, build 3", about.VersionText.Text);
            Assert.Equal("Why Pocket Iris", about.StoryTitle.Text);
            Assert.StartsWith("Pocket Garden", about.FamilyText.Text);
            Assert.Equal(Visibility.Visible, about.FamilyWord.Visibility);
            Assert.Equal("1.5 GB", UpdatePage.Size(1_500_000_000));
            Assert.Equal("Settings", Icons.Get("settings").Title);
            Assert.Equal("Animation is off in settings.", Palisadnik.Motion.RayMotion.Current.Reason);
        }
        finally { Speech.Choose(LanguageChoice.Russian); }
    });

    [Fact]
    public void EveryFlowerHasBothNamesOfRays() => Ui.Run(() =>
    {
        foreach (var flower in Flower.All)
            foreach (var name in new[] { flower.Name, flower.English })
            {
                Assert.NotNull(flower.HeroOf(name) ?? (flower.NameHero == null ? (0, 0) : null));
                var word = Letters.Current.Word(name, flower.HeroOf(name));
                Assert.Equal(49, word.Rays(49).Count(ray => ray.Width > 0));
                if (flower.HeroOf(name) != null) Assert.Single(word.Whole(), ray => ray.Hero);
            }
    });

    private static AboutPage About(string name)
    {
        var page = new AboutPage();
        page.Connect(new AboutInfo(name, "", new BuildVersion(1, 2, 0, 3), "story"));
        return page;
    }
}
