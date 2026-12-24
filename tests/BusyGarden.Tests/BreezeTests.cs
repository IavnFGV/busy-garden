using BusyGarden.Motion;
using Xunit;

namespace BusyGarden.Tests;

public class BreezeTests
{
    private const double Frame = 1 / 60.0;

    // The largest bend at a distance while the hand moves for half a second, and the time of its last move.
    private static (Breeze Wind, double Largest, double Now) Wave(double speed, double distance = 0, double reach = 1)
    {
        var wind = new Breeze();
        double now = 5, largest = 0;
        for (int i = 0; i < 30; i++)
        {
            now += Frame;
            wind.Move(100 + i * speed * Frame, 90, reach, now);
            wind.Advance(now);
            largest = Math.Max(largest, Math.Abs(wind.At(distance, distance, 80)));
        }
        return (wind, largest, now);
    }

    [Fact]
    public void FasterAndCloserIsStronger()
    {
        double quick = Wave(900).Largest;
        Assert.InRange(quick, .5, 1);
        Assert.True(quick > Wave(150).Largest * 1.5);
        Assert.True(Wave(150).Largest > .1, "A slow hand is still seen");
        Assert.True(quick > Wave(900, distance: 80).Largest * 1.5);
        Assert.True(Wave(900, distance: 300).Largest < .001);
        Assert.True(quick > Wave(900, reach: .3).Largest * 1.5);
        Assert.Equal(0, Wave(900, reach: 0).Largest);
    }

    [Fact]
    public void SettlesInASecondWithoutAJump()
    {
        var (wind, _, now) = Wave(900);
        double stop = now + 1, before = wind.At(0, 0, 80);
        while (now < stop - Frame)
        {
            now += Frame;
            wind.Advance(now);
            double bend = wind.At(0, 0, 80);
            Assert.InRange(Math.Abs(bend - before), 0, .2);
            before = bend;
        }
        Assert.InRange(Math.Abs(before), 0, .02);
        wind.Advance(stop + Frame);
        Assert.False(wind.Blowing(stop + Frame));
        Assert.Equal(0, wind.At(0, 0, 80));
    }

    [Fact]
    public void RepeatedPositionDoesNotKeepItBlowing()
    {
        var (wind, _, now) = Wave(900);
        for (int i = 0; i < 80; i++)
        {
            now += Frame;
            wind.Move(100 + 29 * 900 * Frame, 90, 1, now);
            wind.Advance(now);
        }
        Assert.False(wind.Blowing(now));
    }

    [Fact]
    public void HeldWindGoesOnAndThenSettles()
    {
        var wind = new Breeze();
        double now = 5, largest = 0;
        for (int i = 0; i < 180; i++)
        {
            now += Frame;
            wind.Hold(.4, now);
            wind.Advance(now);
            if (i > 120) largest = Math.Max(largest, Math.Abs(wind.At(0, 0, 80)));
        }
        Assert.InRange(largest, .1, .4);
        Assert.False(wind.Blowing(now + 1 + Frame));

        var still = new Breeze(new RayMotion { User = false });
        still.Hold(.4, now);
        Assert.False(still.Blowing(now));
    }

    [Fact]
    public void NothingBendsBeyondTheEdge()
    {
        var (wind, _, _) = Wave(900);
        Assert.Equal(0, wind.At(80 * Breeze.Edge, 0, 80));
        Assert.NotEqual(0, wind.At(80 * (Breeze.Edge - .1), 0, 80));
    }

    [Fact]
    public void CalmStopsAtOnce()
    {
        var (wind, _, now) = Wave(900);
        wind.Calm();
        Assert.False(wind.Blowing(now));
        Assert.Equal(0, wind.At(0, 0, 80));
    }
}
