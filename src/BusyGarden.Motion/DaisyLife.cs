using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>The daisy goes round: its tail runs along the ring. In the header it drops petals first, opens from a bud, then the tail runs and the wind follows.</summary>
public sealed class DaisyLife : FlowerLife
{
    private const int Petals = 6;
    private static double Lap => Timings.Get("lap").Seconds;

    public override RayStroke[] InIcon(Flower flower, int count, double seconds) => HeaderBloom.Circle(flower, count, seconds / Lap,
        Math.Clamp(Math.Min(seconds, Lap - seconds) / Timings.Get("lap-fade").Seconds, 0, 1));

    /// <summary>The tail goes round the ring as far as the file is there and leaves the color behind it. The petals near it stand up.</summary>
    public override RayStroke[] Loading(Flower flower, int count, LanternLoading loading)
    {
        var home = RaySignShape.Of(flower, count);
        var hero = home.Single(ray => ray.Hero);
        var (load, from, turn) = (loading.Load, Math.Atan2(hero.X, -hero.Y), Math.Tau * loading.Share);
        var wave = loading.Time is { } time ? .02 * load * Math.Sin(Math.Tau * time / Timings.Get("drip").Seconds) : 0;
        return [.. home.Select(ray =>
        {
            if (ray.Hero)
            {
                // On the way home from the end there is nowhere to go: the whole turn is made.
                var (radius, angle) = (Math.Sqrt(ray.X * ray.X + ray.Y * ray.Y) + wave, from + turn * load);
                return ray with { X = radius * Math.Sin(angle), Y = -radius * Math.Cos(angle), Angle = ray.Angle + turn * load };
            }
            var way = ((Math.Atan2(ray.X, -ray.Y) - from) % Math.Tau + Math.Tau) % Math.Tau;
            var near = Math.Pow(.5 + .5 * Math.Cos(way - turn), 8);
            return Lit(ray, (turn - way) * count / Math.Tau + 1, load) with { Half = ray.Half + (.05 + wave) * near * load };
        })];
    }

    public override IReadOnlyList<SignTurn> SignTurns { get; } =
    [
        Drop,
        Bud,
        (flower, count, seconds) => HeaderBloom.Circle(flower, count, seconds / Lap, Strength(seconds, "header-life")),
        (flower, count, seconds) => HeaderBloom.Wind(flower, count, seconds, Strength(seconds, "header-life")),
    ];

    public override string SignTiming(int turn) => turn == 0 ? "petal-drop" : "header-life";

    private static double Strength(double seconds, string turn) =>
        MotionEase.At("hover", Math.Min(seconds, Timings.Get(turn).Seconds - seconds) / Timings.Get("hover").Seconds);

    /// <summary>The ring gathers into six petals. Two of them let go, float down and fade, and new ones grow in their places.</summary>
    /// <returns>The rays of the falling petals come after those of the flower.</returns>
    public static RayStroke[] Drop(Flower flower, int count, double seconds)
    {
        var ring = flower.Ring!;
        var strength = Strength(seconds, "petal-drop");
        var rays = Gathered(flower, count, .76, 0, .19, .65);
        rays[^1] = rays[^1] with { X = .93 * Math.Sin(Math.Tau * ring.Turn), Y = -.93 * Math.Cos(Math.Tau * ring.Turn), Half = .1 };
        var falling = new List<RayStroke>();
        // Parts of the whole turn, so another time in the data keeps the picture.
        var part = seconds / Timings.Get("petal-drop").Seconds;
        Leave(1, part - .09);
        Leave(4, part - .29);
        return [.. RaySignShape.Of(flower, count).Zip(rays, (home, ray) => RaySignShape.Blend(home, ray, strength)), .. falling];

        void Leave(int petal, double age)
        {
            const double loose = .125, fly = .55;
            if (age <= 0 || age >= loose + fly || strength <= 0) return;
            var direction = Middle(ring, petal);
            var shake = Math.Min(1, age / loose);
            var wobble = .13 * Math.Sin(Math.Tau * shake) * Math.Sin(Math.PI * shake);
            var fall = Math.Clamp((age - loose) / fly, 0, 1);
            var growth = RaySignShape.Smooth((age - loose) / .475);
            for (var i = 0; i < count; i++)
            {
                var (own, side) = Place(count, i);
                if (own != petal) continue;
                var ray = rays[i];
                if (fall <= 0)
                {
                    rays[i] = Turned(ray, direction, .34, wobble);
                    continue;
                }
                var gone = Turned(ray, direction, .55, .7 * fall + .17 * Math.Sin(Math.Tau * fall));
                falling.Add(gone with
                {
                    X = gone.X + .15 * Math.Sin(Math.Tau * 1.5 * fall) * Math.Sin(Math.PI * fall), Y = gone.Y + .92 * fall * fall + .08 * fall,
                    Angle = gone.Angle + side * .17 * fall, Half = ray.Half * (1 - .24 * fall), Width = ray.Width * (1 - .24 * fall),
                    Opacity = (1 - RaySignShape.Smooth(fall)) * strength,
                });
                // Never quite nothing: a ray keeps its direction for the way back.
                var size = Math.Max(.02, growth);
                rays[i] = ray with { X = ray.X * size, Y = ray.Y * size, Half = ray.Half * size, Width = ray.Width * size, Opacity = growth };
            }
        }
    }

    /// <summary>The ring closes into a bud on a stem, the bud opens and sways.</summary>
    public static RayStroke[] Bud(Flower flower, int count, double seconds)
    {
        var strength = Strength(seconds, "header-life");
        var opening = RaySignShape.Smooth((seconds / Timings.Get("bud-open").Seconds - .38) / .62);
        var sway = .07 * Math.Sin(Math.Tau * seconds / Lap) * opening;
        var (shut, open) = (Gathered(flower, count, .32, -.08, .08, .8), Gathered(flower, count, .77, -.31, .145, .8));
        var rays = shut.Zip(open, (from, to) => RaySignShape.Blend(from, to, opening)).Select(ray => ray with { X = ray.X + sway, Angle = ray.Angle + sway * .5 }).ToArray();
        rays[^1] = rays[^1] with { X = sway * .45, Y = RaySignShape.Mix(.28, .54, opening), Angle = Math.PI / 2 - sway, Half = RaySignShape.Mix(.15, .37, opening) };
        return RaySignShape.Of(flower, count).Zip(rays, (home, ray) => RaySignShape.Blend(home, ray, strength)).ToArray();
    }

    /// <summary>Which petal a ray of the ring goes to, and how far it stands from the middle of it: from -2 to 2.</summary>
    private static (int Petal, double Side) Place(int count, int ray)
    {
        var at = (ray + .5) * Petals / count;
        return ((int)at, (at - (int)at) * 4 - 2);
    }

    private static double Middle(FlowerRing ring, int petal) => Math.Tau * (ring.Turn - .5 / ring.Slots + (petal + .5) / Petals);

    /// <param name="spread">How far apart the rays of a petal stand, for a quarter of it.</param>
    /// <param name="thin">Their width as a part of the width in the ring.</param>
    private static RayStroke[] Gathered(Flower flower, int count, double size, double y, double spread, double thin)
    {
        var ring = flower.Ring!;
        var rays = RaySignShape.Of(flower, count);
        for (var i = 0; i < count; i++)
        {
            var (petal, side) = Place(count, i);
            var angle = Middle(ring, petal) + side * spread;
            var crest = Math.Pow(.5 + .5 * Math.Cos(ring.Crests * angle), ring.CrestPower);
            var (inner, outer) = (size * (1 - (.28 + .24 * crest)) * .82, size * (1 - .1 * Math.Abs(side)));
            var middle = (inner + outer) / 2;
            rays[i] = rays[i] with { X = Math.Sin(angle) * middle, Y = y - Math.Cos(angle) * middle, Angle = angle - Math.PI / 2, Half = (outer - inner) / 2, Width = rays[i].Width * thin };
        }
        return rays;
    }

    private static RayStroke Turned(RayStroke ray, double direction, double pivot, double turn)
    {
        var (px, py) = (pivot * Math.Sin(direction), -pivot * Math.Cos(direction));
        var (dx, dy) = (ray.X - px, ray.Y - py);
        return ray with { X = px + dx * Math.Cos(turn) - dy * Math.Sin(turn), Y = py + dx * Math.Sin(turn) + dy * Math.Cos(turn), Angle = ray.Angle + turn };
    }
}
