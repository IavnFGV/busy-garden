using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>A rainbow runs along the veins of the iris. In the header a light wind and a falling petal follow it. It never folds into a bud.</summary>
public sealed class IrisLife : FlowerLife
{
    private static double Lap => Timings.Get("lap").Seconds;
    private static double Header => Timings.Get("header-life").Seconds;

    // A menu is looked at for a second: only the rainbow, once.
    public override RayStroke[] InIcon(Flower flower, int count, double seconds) => Rainbow(flower, count, seconds, Lap);

    /// <summary>It drinks the rainbow: the color goes up from the stem along the veins, and the petals breathe.</summary>
    public override RayStroke[] Loading(Flower flower, int count, LanternLoading loading)
    {
        var (load, time) = (loading.Load, loading.Time ?? 0);
        var rays = RaySignShape.Of(flower, count, new(1, 0, .05 * load * Math.Sin(Math.Tau * time / Lap)));
        var (top, bottom) = (rays.Min(ray => ray.Y), rays.Max(ray => ray.Y));
        const double soft = .12;
        return [.. rays.Select(ray =>
        {
            var height = (bottom - ray.Y) / (bottom - top);
            var lit = (loading.Share * (1 + soft) - height) / soft;
            return Lit(ray, lit, load) with { Rainbow = ray.Hero ? 0 : load * Math.Clamp(lit, 0, 1), Hue = height * .8 - time / Lap };
        })];
    }

    public override IReadOnlyList<SignTurn> SignTurns { get; } = [(flower, count, seconds) => Rainbow(flower, count, seconds, Header), Wind, Petal];

    private static double Strength(double seconds, double life) => MotionEase.At("flight", Math.Min(seconds, life - seconds) / Timings.Get("flight").Seconds);

    /// <summary>Colors run along the veins from the middle to the edges.</summary>
    public static RayStroke[] Rainbow(Flower flower, int count, double seconds, double life)
    {
        var strength = Strength(seconds, life);
        return RaySignShape.Of(flower, count).Select(ray => ray.Hero ? ray :
            ray with { Rainbow = strength, Hue = Math.Sqrt(ray.X * ray.X + ray.Y * ray.Y) * .55 - seconds / Lap }).ToArray();
    }

    public static RayStroke[] Wind(Flower flower, int count, double seconds) =>
        RaySignShape.Of(flower, count, new(1, 0, .11 * Strength(seconds, Header) * Math.Sin(Math.Tau * seconds / Lap)));

    /// <summary>A side petal lets go, floats down and fades; when it is gone, it grows again in its place. Then the other one.</summary>
    public static RayStroke[] Petal(Flower flower, int count, double seconds)
    {
        var home = RaySignShape.Of(flower, count);
        var side = (int)(seconds / Lap) % 2 == 0 ? 1 : -1;
        var age = seconds >= Header ? 1 : seconds % Lap / Lap;
        var (loose, fall, grow) = (Math.Min(1, age / .12), Math.Clamp((age - .12) / .43, 0, 1), RaySignShape.Smooth((age - .55) / .4));
        var turn = age < .55 ? side * (.1 * Math.Sin(Math.Tau * loose) + .9 * fall) + .2 * Math.Sin(Math.Tau * fall) : 0;
        var (size, x, y) = age < .55 ? (1.0, .16 * Math.Sin(Math.Tau * fall), .95 * fall * fall + .1 * fall) : (Math.Max(.02, grow), 0.0, 0.0);
        var sides = flower.Sides(count);
        for (var i = 0; i < sides.Count; i++)
        {
            if (sides[i] != side) continue;
            var ray = home[i];
            var (px, py) = (side * .35, -.02);
            var (dx, dy) = ((ray.X - px) * size, (ray.Y - py) * size);
            home[i] = ray with
            {
                X = px + dx * Math.Cos(turn) - dy * Math.Sin(turn) + x, Y = py + dx * Math.Sin(turn) + dy * Math.Cos(turn) + y,
                Angle = ray.Angle + turn, Half = ray.Half * size, Bend = ray.Bend * size,
                Opacity = age < .55 ? 1 - RaySignShape.Smooth(fall) : grow,
            };
        }
        return home;
    }
}
