using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <param name="Rainbow">How much of the color comes from the rainbow of the family instead of the colors of the program.</param>
/// <param name="Hue">The place in the rainbow, it goes round.</param>
/// <param name="Along">The corner of a hero, as of a tick, from the middle of the ray along it; Across is to the side. Both 0: no corner.</param>
/// <param name="Taper">How much wider the end is than the start.</param>
/// <param name="Fan">How far the ray is open into its Blades, see RayShape. Below zero they are turned over.</param>
public readonly record struct RayStroke(double X, double Y, double Angle, double Half, double Width,
    double Bend = 0, RayPart Part = RayPart.Petal, bool Hero = false, double Opacity = 1, double Fill = 1, double Rainbow = 0, double Hue = 0,
    double Along = 0, double Across = 0, double Taper = 0, double Fan = 0, DataRay[]? Blades = null)
{
    public RayStroke(DataRay ray) : this(ray.X, ray.Y, ray.Angle, ray.Half, ray.Width, ray.Bend, ray.Part, ray.Hero, Along: ray.Along, Across: ray.Across, Taper: ray.Taper, Fan: ray.Fan, Blades: ray.Blades) { }
    public DataRay Ray => new(X, Y, Angle, Half, Width, Bend, Part, Hero, Along, Across, Taper, Fan, Blades);
}

public static class MotionEase
{
    public static double At(string name, double progress)
    {
        var t = Math.Clamp(progress, 0, 1);
        return Timings.Get(name).Ease switch
        {
            Ease.Smooth => t * t * (3 - 2 * t),
            Ease.InCubic => t * t * t,
            Ease.OutCubic => 1 - Math.Pow(1 - t, 3),
            Ease.InOutCubic => t < .5 ? 4 * t * t * t : 1 - Math.Pow(2 - 2 * t, 3) / 2,
            Ease.OutInCubic => t < .44 ? 1 - Math.Pow(1 - t / .44, 3) : 1 - Math.Pow((t - .44) / .56, 3),
            Ease.Damped => 6 * Math.Pow(1 - t, 2) * Math.Sin(5 * Math.PI * t),
            Ease.InQuad => t * t,
            Ease.InExpo => (Math.Pow(2, 7 * t) - 1) / 127,
            _ => t
        };
    }
}

public static class RaySignShape
{
    public static RayStroke[] Of(Flower flower, int count) => Of(flower, count, FlowerPose.Rest);
    public static RayStroke[] Of(Flower flower, int count, FlowerPose pose) => flower.Rays(count, pose).Select(ray => new RayStroke(ray)).ToArray();
    public static RayStroke[] Icon(Flower flower, int size, int count)
    {
        var home = Of(flower, count);
        if (flower.OwnAt(size)) return home;
        var icon = flower.Icons.FirstOrDefault(item => size <= item.UpTo) ?? flower.Icons[^1];
        var rays = RayLines.Cut(icon.Lines, icon.Box, icon.Width, count + 1).Select(ray => new RayStroke(ray)).ToArray();
        if (flower.Ring is null) return RayPairs.Order(home, rays);
        var hero = Array.FindIndex(rays, ray => ray.Hero);
        var target = Array.FindIndex(home, ray => ray.Hero);
        (rays[hero], rays[target]) = (rays[target], rays[hero]);
        return rays;
    }

    public static double Mix(double a, double b, double p) => a + (b - a) * p;
    public static double Smooth(double p) => Math.Clamp(p, 0, 1) is var t ? t * t * (3 - 2 * t) : 0;
    public static double Turn(double source, double to)
    {
        var turn = (to - source + Math.PI / 2) % Math.PI;
        if (turn < 0) turn += Math.PI;
        return turn - Math.PI / 2;
    }

    public static RayStroke Blend(RayStroke source, RayStroke to, double p)
    {
        if (p <= 0) return source;
        if (p >= 1) return to;
        var turn = Turn(source.Angle, to.Angle);
        var side = Math.Cos(to.Angle - source.Angle - turn) < 0 ? -1 : 1; // Turned over, it bends to the other side.
        return source with
        {
            X = Mix(source.X, to.X, p), Y = Mix(source.Y, to.Y, p), Angle = source.Angle + turn * p,
            Half = Mix(source.Half, to.Half, p), Width = Mix(source.Width, to.Width, p),
            Bend = Mix(source.Bend, side * to.Bend, p), Along = Mix(source.Along, side * to.Along, p), Across = Mix(source.Across, side * to.Across, p), Opacity = Mix(source.Opacity, to.Opacity, p), Fill = Mix(source.Fill, to.Fill, p),
            Rainbow = Mix(source.Rainbow, to.Rainbow, p), Hue = to.Rainbow > 0 ? to.Hue : source.Hue,
            Taper = Mix(source.Taper, side * to.Taper, p), Fan = Mix(source.Fan, side * to.Fan, p), Blades = to.Blades ?? source.Blades
        };
    }

    public static double Delay(int count, int i) => i >= count ? 0 : Timings.Get("morph-stagger").Seconds * (i + .5) / count;
}

public static class SignMorph
{
    public static RayStroke[] Frame(IReadOnlyList<RayStroke> source, IReadOnlyList<RayStroke> to, double progress,
        RayMotion? policy = null, string timing = "morph")
    {
        if (source.Count != to.Count) throw new ArgumentException("Ray counts must match.");
        if (policy?.Allows(RayRole.Morph) == false || progress >= 1) return to.ToArray();
        var duration = Timings.Get(timing).Seconds;
        var stagger = Math.Min(Timings.Get("morph-stagger").Seconds, duration / 2);
        return Enumerable.Range(0, source.Count).Select(i =>
        {
            var delay = RaySignShape.Delay(source.Count - 1, i) * stagger / Timings.Get("morph-stagger").Seconds;
            return RaySignShape.Blend(source[i], to[i], MotionEase.At(timing, (progress * duration - delay) / (duration - stagger)));
        }).ToArray();
    }
}

public sealed class RaySignMotion
{
    private RayStroke[] source, target;
    private double entered;
    private readonly RayMotion policy;
    private readonly Flower flower;
    private readonly int count;
    public RaySignMotion(Flower flower, int count, RayMotion policy)
    {
        this.policy = policy;
        this.flower = flower;
        this.count = count;
        source = target = RaySignShape.Of(flower, count);
    }
    public void SetFlower(double now) => Set(RaySignShape.Of(flower, count), now);
    public void SetIcon(int size, double now) => Set(RaySignShape.Icon(flower, size, count), now);
    public void SetMenu(RayIcon icon, double now) => Set(MenuIconMorph.Frame(flower, icon, 0, count), now);

    public void Set(IReadOnlyList<RayStroke> next, double now)
    {
        if (next.Count != target.Length) throw new ArgumentException("Ray counts must match.", nameof(next));
        source = Frame(now);
        target = next.ToArray();
        entered = now;
    }
    public RayStroke[] Frame(double now)
    {
        if (!policy.Allows(RayRole.Morph)) source = target;
        return SignMorph.Frame(source, target, Progress(now), policy);
    }
    public bool Moving(double now) => policy.Allows(RayRole.Morph) && Progress(now) < 1 && !source.SequenceEqual(target);
    private double Progress(double now) => (now - entered) / Timings.Get("morph").Seconds;
}
