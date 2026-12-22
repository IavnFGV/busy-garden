using System.Collections.Concurrent;
using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

/// <summary>One of the things a flower does in the header under the mouse. It starts and ends with the flower at rest.</summary>
public sealed record SignTurn(double Seconds, Func<Flower, int, double, RayStroke[]> Frame);

/// <summary>
/// How one flower comes to life. The library decides when: under the mouse, on the way to a window, animation switched off.
/// The flower decides how. This class itself is a calm flower: an icon gathers into it and it stands still.
/// Every frame has all the rays of the flower in its own order, and each life starts and ends with the flower at rest.
/// </summary>
public class FlowerLife
{
    private static readonly FlowerLife Calm = new();
    private static readonly ConcurrentDictionary<string, FlowerLife> Lives = new() { ["daisy"] = new DaisyLife(), ["iris"] = new IrisLife() };

    public static FlowerLife Of(Flower flower) => Lives.GetValueOrDefault(flower.Id, Calm);

    /// <summary>For a flower that is still being drawn in its own program. A finished one has its place in the list above.</summary>
    public static void Register(string flower, FlowerLife life) => Lives[flower] = life;

    /// <summary>From the drawing of an icon to the flower; the way back is the same. The shape has its rays in the order of the flower.</summary>
    /// <param name="progress">From 0 to 1, already through Ease.</param>
    public virtual RayStroke[] Turn(Flower flower, RayStroke[] shape, RayStroke[] home, double progress)
    {
        var frame = home.Select((ray, i) => RaySignShape.Blend(shape[i], ray, progress)).ToArray();
        var hero = Array.FindIndex(home, ray => ray.Hero);
        var angle = Math.Atan2(home[hero].X, -home[hero].Y);
        var hop = Math.Sin(Math.PI * progress) * .12 / .69;
        frame[hero] = frame[hero] with { X = frame[hero].X + Math.Sin(angle) * hop, Y = frame[hero].Y - Math.Cos(angle) * hop };
        return frame;
    }

    /// <summary>The pace of the turn. A flower that has several steps in it keeps the time even and eases each step itself.</summary>
    public virtual double Ease(double progress) => MotionEase.At("menu-morph", progress);

    /// <summary>What the rays of an icon gather into first: they take the shortest way there.</summary>
    public virtual RayStroke[] Gathers(Flower flower, int count) => RaySignShape.Of(flower, count);

    public virtual double TurnSeconds => Timings.Get("hover").Seconds;

    /// <summary>The mouse went away: true to go back by the same way, false to go straight to the icon.</summary>
    public virtual bool SameWayBack => false;

    /// <summary>How long it lives in an icon after it has opened. 0: it stands still until the mouse goes away.</summary>
    public virtual double IconSeconds => 0;

    /// <summary>After its life in an icon the drawing comes back for a moment and everything starts again.</summary>
    public virtual bool Repeats => false;

    public virtual RayStroke[] InIcon(Flower flower, int count, double seconds) => RaySignShape.Of(flower, count);

    /// <summary>What it does in the header under the mouse, one after another and round again. The next visit of the mouse starts with the next one.</summary>
    public virtual IReadOnlyList<SignTurn> SignTurns => [];

    /// <summary>How long the flower takes to turn into its name. 0: the rays simply go to their places.</summary>
    public virtual double NameSeconds => 0;

    /// <summary>From the flower to its name; the way back is the same. The name has its rays in the order of the flower.</summary>
    public virtual RayStroke[] Write(RayStroke[] home, RayStroke[] name, double progress) => throw new NotSupportedException();
}

/// <summary>The daisy goes round: its tail runs along the ring, in the header the wind follows.</summary>
public sealed class DaisyLife : FlowerLife
{
    private static double Lap => Timings.Get("lap").Seconds;
    private static double Header => Timings.Get("header-life").Seconds;

    public override double IconSeconds => Lap;
    public override bool Repeats => true;

    public override RayStroke[] InIcon(Flower flower, int count, double seconds) => HeaderBloom.Circle(flower, count, seconds / Lap,
        Math.Clamp(Math.Min(seconds, Lap - seconds) / Timings.Get("lap-fade").Seconds, 0, 1));

    public override IReadOnlyList<SignTurn> SignTurns { get; } =
    [
        new(Header, (flower, count, seconds) => HeaderBloom.Circle(flower, count, seconds / Lap, Strength(seconds))),
        new(Header, (flower, count, seconds) => HeaderBloom.Wind(flower, count, seconds, Strength(seconds))),
    ];

    private static double Strength(double seconds) => MotionEase.At("hover", Math.Min(seconds, Header - seconds) / Timings.Get("hover").Seconds);
}
