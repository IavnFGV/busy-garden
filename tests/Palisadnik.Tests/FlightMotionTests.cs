using Palisadnik.Motion;
using Xunit;

namespace Palisadnik.Tests;

public sealed class FlightMotionTests
{
    [Fact]
    public void WindowGrowsFromRowAndSignLandsInHeader()
    {
        var row = new FlightBox(20, 200, 60, 60);
        var window = new FlightBox(400, 100, 800, 600);
        var header = new FlightBox(416, 110, 32, 32);
        var start = FlightMotion.At(row, window, header, 0);
        var middle = FlightMotion.At(row, window, header, .5);
        var end = FlightMotion.At(row, window, header, 1);
        Assert.Equal(row, start.Window);
        Assert.Equal(row, start.Sign);
        Assert.Equal(0, start.WindowOpacity);
        Assert.Equal(window, end.Window);
        Assert.Equal(header, end.Sign);
        Assert.Equal(1, end.WindowOpacity);
        Assert.InRange(middle.Window.Width, row.Width, window.Width);
        Assert.InRange(middle.Sign.Width, header.Width, row.Width);
        Assert.True(middle.Sign.Y < (row.Y + header.Y) / 2);
    }

    [Fact]
    public void MenuIconStartsAtItsOwnBoundsAndMorphsWhileWindowGrows()
    {
        var button = new FlightBox(20, 200, 180, 40);
        var icon = new FlightBox(28, 208, 24, 24);
        var window = new FlightBox(400, 100, 800, 600);
        var header = new FlightBox(416, 110, 24, 24);
        Assert.Equal(icon, FlightMotion.At(button, window, header, 0, icon).Sign);
        Assert.Equal(button, FlightMotion.At(button, window, header, 0, icon).Window);
        Assert.Equal(header, FlightMotion.At(button, window, header, 1, icon).Sign);
        Assert.Equal(0, FlightMotion.MenuMorph(0));
        Assert.Equal(.5, FlightMotion.MenuMorph(.25));
        Assert.Equal(1, FlightMotion.MenuMorph(1));
    }

    [Fact]
    public void GearFliesToTheSettingsAsAGearAndAnotherIconBecomesIt()
    {
        foreach (var p in new[] { 0, .3, .5, 1 }) Assert.Equal((true, 0), FlightMotion.IconToIcon(p, same: true));
        Assert.Equal((false, 0), FlightMotion.IconToIcon(0, same: false));
        Assert.Equal((true, 1), FlightMotion.IconToIcon(.5, same: false));
        Assert.Equal((true, 0), FlightMotion.IconToIcon(1, same: false));
    }

    [Fact]
    public void NativeMenuRowUsesASquareSign()
    {
        Assert.Equal(new FlightBox(20, 200, 40, 40), FlightMotion.IconIn(new(20, 200, 180, 40)));
    }

}
