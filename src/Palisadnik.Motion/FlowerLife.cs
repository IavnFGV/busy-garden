using System.Collections.Concurrent;
using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

/// <summary>
/// How one flower comes to life. The library decides when: under the mouse, on the way to a window, animation switched off.
/// The flower decides how. This class itself is a calm flower: an icon gathers into it and it stands still.
/// Every frame has all the rays of the flower in its own order, and each life starts and ends with the flower at rest.
/// </summary>
public class FlowerLife
{
    private static readonly FlowerLife Calm = new();
    private static readonly ConcurrentDictionary<string, FlowerLife> Lives = new() { ["daisy"] = new DaisyLife() };

    public static FlowerLife Of(Flower flower) => Lives.GetValueOrDefault(flower.Id, Calm);

    /// <summary>For a flower that is still being drawn in its own program. A finished one has its place in the list above.</summary>
    public static void Register(string flower, FlowerLife life) => Lives[flower] = life;

    /// <summary>From the drawing of an icon to the flower; the way back is the same. The shape has its rays in the order of the flower.</summary>
    /// <param name="progress">Already eased, from 0 to 1.</param>
    public virtual RayStroke[] Turn(RayStroke[] shape, RayStroke[] flower, double progress)
    {
        var frame = flower.Select((ray, i) => RaySignShape.Blend(shape[i], ray, progress)).ToArray();
        var hero = Array.FindIndex(flower, ray => ray.Hero);
        var angle = Math.Atan2(flower[hero].X, -flower[hero].Y);
        var hop = Math.Sin(Math.PI * progress) * .12 / .69;
        frame[hero] = frame[hero] with { X = frame[hero].X + Math.Sin(angle) * hop, Y = frame[hero].Y - Math.Cos(angle) * hop };
        return frame;
    }

    /// <summary>How long it lives in an icon after it has opened. 0: it stands still until the mouse goes away.</summary>
    public virtual double IconSeconds => 0;

    /// <summary>After its life in an icon the drawing comes back for a moment and everything starts again.</summary>
    public virtual bool Repeats => false;

    public virtual RayStroke[] InIcon(Flower flower, int count, double seconds) => RaySignShape.Of(flower, count);

    /// <summary>How long it lives in the header under the mouse. 0: it stands still.</summary>
    public virtual double SignSeconds => 0;

    public virtual RayStroke[] InSign(Flower flower, int count, double seconds) => RaySignShape.Of(flower, count);
}

/// <summary>The daisy goes round: its tail runs along the ring, in the header the wind follows.</summary>
public sealed class DaisyLife : FlowerLife
{
    private static double Lap => Timings.Get("lap").Seconds;
    private static double Header => Timings.Get("header-life").Seconds;

    public override double IconSeconds => Lap;
    public override double SignSeconds => 2 * Header;
    public override bool Repeats => true;

    public override RayStroke[] InIcon(Flower flower, int count, double seconds) => HeaderBloom.Circle(flower, count, seconds / Lap,
        Math.Clamp(Math.Min(seconds, Lap - seconds) / Timings.Get("lap-fade").Seconds, 0, 1));

    public override RayStroke[] InSign(Flower flower, int count, double seconds)
    {
        var local = seconds % Header;
        var strength = MotionEase.At("hover", Math.Min(local, Header - local) / Timings.Get("hover").Seconds);
        return (int)(seconds / Header) % 2 == 0 ? HeaderBloom.Circle(flower, count, local / Lap, strength) : HeaderBloom.Wind(flower, count, local, strength);
    }
}
