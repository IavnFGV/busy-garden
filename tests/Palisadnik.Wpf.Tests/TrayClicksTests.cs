using System.Windows;
using Xunit;

namespace Palisadnik.Wpf.Tests;

[Collection("Animations")] // The second one needs the menu to be on its way.
public sealed class TrayClicksTests
{
    [Fact]
    public void SecondClickInTimeOpensTheWindow()
    {
        var clicks = new TrayClicks(500);
        Assert.Equal([false, true, false, false, true], new long[] { 0, 500, 700, 1300, 1400 }.Select(clicks.Mouse));
        Assert.Equal([true, false, true], new long[] { 1500, 1510, 2100 }.Select(clicks.Key)); // Keys never make a double click.
        Assert.False(clicks.Mouse(2110));
    }

    [Fact]
    public Task MenuOnItsWayClosesForTheWindow() => Ui.Run(async () =>
    {
        var (user, system) = (Animations.User, Palisadnik.Motion.RayMotion.Current.System);
        var menu = new TrayMenu("Ирис") { Unwatched = true, Items = [new("Выйти", () => { })] };
        try
        {
            Animations.User = Palisadnik.Motion.RayMotion.Current.System = true;
            menu.Toggle(new System.Drawing.Rectangle(-3000, -3000, 16, 16));
            Assert.True(menu.IsVisible);
            menu.Dismiss();
            for (var i = 0; i < 150 && menu.IsVisible; i++) await Task.Delay(20);
            Assert.False(menu.IsVisible);
        }
        finally
        {
            menu.CloseForGood();
            (Animations.User, Palisadnik.Motion.RayMotion.Current.System) = (user, system);
        }
    });
}
