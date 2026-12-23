using System.Windows;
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
            Assert.Equal("Pocket Iris. Version 1.2.0, build 3", about.VersionText.Text);
            Assert.Equal("Why Pocket Iris", about.StoryTitle.Text);
            Assert.StartsWith("Busy Garden", about.FamilyText.Text);
            Assert.Equal("Pocket Iris", about.NameText.Text);
            Assert.Equal("1.5 GB", UpdatePage.Size(1_500_000_000));
            Assert.Equal("Settings", Icons.Get("settings").Title);
            Assert.Equal("Animation is off in settings.", BusyGarden.Motion.RayMotion.Current.Reason);
        }
        finally { Speech.Choose(LanguageChoice.Russian); }
    });

    private static AboutPage About(string name)
    {
        var page = new AboutPage();
        page.Connect(new AboutInfo(name, "", new BuildVersion(1, 2, 0, 3), "story"));
        return page;
    }
}
