using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>The seeds of the sunflower look for their places, light runs over them, the head turns after the sun, and the wind goes through the petals. A download grows the seeds along the spiral.</summary>
public sealed class SunflowerLife : FlowerLife
{
    private const double Small = .3; // A seed that is not here yet: its place is seen.

    private static double Lap => Timings.Get("lap").Seconds;
    private static double Header => Timings.Get("header-life").Seconds;

    private static double Strength(double seconds, double life) => MotionEase.At("flight", Math.Min(seconds, life - seconds) / Timings.Get("flight").Seconds);

    public override RayStroke[] InIcon(Flower flower, int count, double seconds) => Light(flower, count, seconds, Lap);

    public override IReadOnlyList<SignTurn> SignTurns { get; } =
        [Packing, Sun, Wind, (flower, count, seconds) => Light(flower, count, seconds, Header)];

    /// <summary>As many seeds are full as there is of the file. The petals of the part that is not here yet are pale.</summary>
    public override RayStroke[] Loading(Flower flower, int count, LanternLoading loading)
    {
        var home = RaySignShape.Of(flower, count);
        var hero = home[^1];
        return [.. home[..^1].Select(ray => Petal(ray, hero, out var place) ? Lit(ray, loading.Share * (1 + Soft) / Soft - place / Soft, loading.Load) : ray),
            hero with { Blades = Each(hero, (blade, k, n) => Sized(blade, RaySignShape.Mix(1, RaySignShape.Mix(Small, 1, RaySignShape.Smooth((loading.Share * (n + 5) - k) / 5)), loading.Load))) }];
    }
    private const double Soft = .12;

    /// <summary>The golden angle goes a little astray: the spirals part and come together again without a gap.</summary>
    public static RayStroke[] Packing(Flower flower, int count, double seconds)
    {
        var rays = RaySignShape.Of(flower, count);
        var astray = .055 * Strength(seconds, Header) * Math.Sin(Math.Tau * seconds / Header);
        rays[^1] = rays[^1] with { Blades = Each(rays[^1], (blade, k, _) => Turned(blade, k * astray)) };
        return rays;
    }

    /// <summary>A light runs over the seeds from the middle to the edge: they swell one after another.</summary>
    public static RayStroke[] Light(Flower flower, int count, double seconds, double life)
    {
        var rays = RaySignShape.Of(flower, count);
        var (strength, at) = (Strength(seconds, life), seconds % Lap / Lap * 1.3 - .15);
        rays[^1] = rays[^1] with { Blades = Each(rays[^1], (blade, k, n) => Sized(blade, 1 + .45 * strength * Math.Max(0, 1 - Math.Abs((double)k / n - at) / .15))) };
        return rays;
    }

    /// <summary>The head turns to one side and to the other, as if the sun went by. The seeds are a little dome, so they go before the petals.</summary>
    public static RayStroke[] Sun(Flower flower, int count, double seconds)
    {
        var rays = RaySignShape.Of(flower, count);
        var hero = rays[^1];
        var turn = -.75 * Strength(seconds, Header) * Math.Sin(Math.Tau * seconds / Header);
        var (c, s) = (Math.Cos(turn), Math.Sin(turn));
        for (var i = 0; i < rays.Length - 1; i++)
            if (Petal(rays[i], hero, out _))
            {
                var ray = rays[i];
                var x = (ray.X - hero.X) * c + .12 * (hero.Half - Math.Sqrt(Math.Pow(ray.X - hero.X, 2) + Math.Pow(ray.Y - hero.Y, 2))) * s;
                rays[i] = ray with { X = hero.X + x, Angle = Narrow(ray.Angle, c), Half = ray.Half * Shorter(ray.Angle, c), Bend = ray.Bend * c / Shorter(ray.Angle, c) };
            }
        rays[^1] = hero with { Blades = Each(hero, (blade, _, _) => blade with
        {
            X = blade.X * c + .4 * (1 - blade.X * blade.X - blade.Y * blade.Y) * s, Angle = Narrow(blade.Angle, c), Half = blade.Half * Shorter(blade.Angle, c),
        }) };
        return rays;

        static double Shorter(double angle, double c) => Math.Sqrt(Math.Pow(Math.Cos(angle) * c, 2) + Math.Pow(Math.Sin(angle), 2));
        static double Narrow(double angle, double c) => Math.Atan2(Math.Sin(angle), Math.Cos(angle) * c); // It stays on its side of the vertical: c is never below 0.
    }

    public static RayStroke[] Wind(Flower flower, int count, double seconds)
    {
        var rays = RaySignShape.Of(flower, count);
        var (hero, strength) = (rays[^1], .11 * Strength(seconds, Header));
        return [.. rays.Select(ray =>
        {
            if (!Petal(ray, hero, out var place)) return ray;
            var turn = strength * Math.Pow(Math.Sin(Math.Tau * (seconds / Lap - place * 2)), 3);
            var (x, y, c, s) = (ray.X - hero.X, ray.Y - hero.Y, Math.Cos(turn), Math.Sin(turn));
            return ray with { X = hero.X + x * c - y * s, Y = hero.Y + x * s + y * c, Angle = ray.Angle + turn };
        })];
    }

    /// <summary>The stem is among the rays too, it does not go with the petals.</summary>
    /// <param name="place">The place around the head from the top clockwise, from 0 to 1.</param>
    private static bool Petal(RayStroke ray, RayStroke hero, out double place)
    {
        var (x, y) = (ray.X - hero.X, ray.Y - hero.Y);
        place = (Math.Atan2(-x, y) + Math.PI) / Math.Tau;
        return !ray.Hero && Math.Sqrt(x * x + y * y) < 2 * hero.Half - .02;
    }

    private static DataRay[] Each(RayStroke hero, Func<DataRay, int, int, DataRay> change) => [.. hero.Blades!.Select((blade, k) => change(blade, k, hero.Blades!.Length))];
    private static DataRay Sized(DataRay blade, double size) => blade with { Half = blade.Half * size, Width = blade.Width * size };

    private static DataRay Turned(DataRay blade, double turn)
    {
        var (c, s) = (Math.Cos(turn), Math.Sin(turn));
        return blade with { X = blade.X * c - blade.Y * s, Y = blade.X * s + blade.Y * c, Angle = blade.Angle + turn };
    }
}
