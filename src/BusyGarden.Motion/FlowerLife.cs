using System.Collections.Concurrent;
using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>One of the things a flower does in the header under the mouse. It lasts SignTiming and starts and ends with the flower at rest.
/// Rays that leave the flower and fade, as those of a falling petal, come after its own and are never the hero.</summary>
public delegate RayStroke[] SignTurn(Flower flower, int count, double seconds);

/// <summary>
/// How one flower comes to life. The library decides when, by the tables of data/motion.json: under the mouse, on the way to a window, animation switched off.
/// The flower decides how. This class itself is a calm flower: an icon gathers into it and it stands still.
/// Every frame has all the rays of the flower in its own order, only a turn in the header may add some after them, and each life starts and ends with the flower at rest.
/// </summary>
public class FlowerLife
{
    private static readonly FlowerLife Calm = new();
    private static readonly ConcurrentDictionary<string, FlowerLife> Lives = new() { ["daisy"] = new DaisyLife(), ["iris"] = new IrisLife(), ["eyebright"] = new EyebrightLife(), ["forget-me-not"] = new ForgetMeNotLife(), ["sunflower"] = new SunflowerLife() };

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

    /// <summary>The pace of the turn.</summary>
    public virtual double Ease(double progress) => MotionEase.At("menu-morph", progress);

    /// <summary>Its life in an icon, for the time "lap": the icon has opened, soon it comes back.</summary>
    public virtual RayStroke[] InIcon(Flower flower, int count, double seconds) => RaySignShape.Of(flower, count);

    /// <summary>What it does in the header under the mouse, one after another and round again. The next visit of the mouse starts with the next one.</summary>
    public virtual IReadOnlyList<SignTurn> SignTurns => [];

    /// <summary>How it shows a download, by the table UP. Null: it has no way of its own and gathers into the icon of an update.</summary>
    /// <param name="loading">Load is 0 for the flower at rest: the picture begins and ends there. Share is how much of the file is here.</param>
    public virtual RayStroke[]? Loading(Flower flower, int count, LanternLoading loading) => null;

    /// <summary>A ray that the download has not reached yet is pale.</summary>
    /// <param name="lit">From 0 to 1. In few steps: rays of one opacity are drawn as one picture.</param>
    protected static RayStroke Lit(RayStroke ray, double lit, double load) =>
        ray with { Opacity = RaySignShape.Mix(1, RaySignShape.Mix(.25, 1, Math.Round(Math.Clamp(lit, 0, 1) * 6) / 6), load) };

    /// <summary>The name of the time of one of SignTurns, if it is not the common one.</summary>
    public virtual string SignTiming(int turn) => "header-life";
}
