using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

/// <summary>The iris opens out of a bud. In the header a rainbow, a light wind and a falling petal follow.</summary>
public sealed class IrisLife : FlowerLife
{
    private static double Fold => Timings.Get("fold").Seconds;
    private static double Open => Timings.Get("morph").Seconds;
    private static double Shut => Timings.Get("hover").Seconds;
    private static double Shake => Timings.Get("shake").Seconds;
    private static double Lap => Timings.Get("lap").Seconds;
    private static double Header => Timings.Get("header-life").Seconds;

    public override double Ease(double progress) => progress;
    public override double TurnSeconds => Fold + Open;
    public override bool SameWayBack => true;
    public override RayStroke[] Gathers(Flower flower, int count) => RaySignShape.Of(flower, count, new(0));

    public override RayStroke[] Turn(Flower flower, RayStroke[] shape, RayStroke[] home, double progress)
    {
        var gathered = Fold / TurnSeconds;
        if (progress >= 1) return home;
        if (progress >= gathered) return RaySignShape.Of(flower, home.Length - 1, new((progress - gathered) / (1 - gathered)));
        var share = MotionEase.At("fold", progress / gathered);
        return Gathers(flower, home.Length - 1).Select((ray, i) => RaySignShape.Blend(shape[i], ray, share)).ToArray();
    }

    // A menu is looked at for a second: only the rainbow, once.
    public override double IconSeconds => Header;
    public override RayStroke[] InIcon(Flower flower, int count, double seconds) => Rainbow(flower, count, seconds);

    public override IReadOnlyList<SignTurn> SignTurns { get; } =
    [
        new(Shut + Open + Shake, Bud),
        new(Header, Rainbow),
        new(Header, Wind),
        new(Header, Petal),
    ];

    private static double Strength(double seconds) => MotionEase.At("flight", Math.Min(seconds, Header - seconds) / Timings.Get("flight").Seconds);

    public static RayStroke[] Bud(Flower flower, int count, double seconds)
    {
        var open = seconds < Shut ? 1 - seconds / Shut : Math.Min(1, (seconds - Shut) / Open);
        var swing = MotionEase.At("shake", (seconds - Shut - Open) / Shake) * Math.PI / 180;
        return RaySignShape.Of(flower, count, new(open, swing));
    }

    /// <summary>Colors run along the veins from the middle to the edges.</summary>
    public static RayStroke[] Rainbow(Flower flower, int count, double seconds)
    {
        var strength = Strength(seconds);
        return RaySignShape.Of(flower, count).Select(ray => ray.Hero ? ray :
            ray with { Rainbow = strength, Hue = Math.Sqrt(ray.X * ray.X + ray.Y * ray.Y) * .55 - seconds / Lap }).ToArray();
    }

    public static RayStroke[] Wind(Flower flower, int count, double seconds) =>
        RaySignShape.Of(flower, count, new(1, 0, .11 * Strength(seconds) * Math.Sin(Math.Tau * seconds / Lap)));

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

    public override double NameSeconds => Timings.Get("hero-run").Seconds;

    /// <summary>The hero runs along the line as a text cursor, the rays lie down behind it as letters. Then it takes its own place in the word.</summary>
    public override RayStroke[] Write(RayStroke[] home, RayStroke[] name, double progress)
    {
        const double fly = .18, arrive = .8;
        if (progress <= 0) return home;
        if (progress >= 1) return name;
        var (left, right) = (name.Min(ray => ray.X) - .3, name.Max(ray => ray.X) + .3);
        return home.Select((ray, i) =>
        {
            RayStroke Cursor(double x) => ray with { X = x, Y = 0, Angle = Math.PI / 2, Half = 1.02, Bend = 0 };
            if (ray.Hero)
                return progress < fly ? RaySignShape.Blend(ray, Cursor(left), RaySignShape.Smooth(progress / fly))
                    : progress < arrive ? Cursor(RaySignShape.Mix(left, right, MotionEase.At("hero-run", (progress - fly) / (arrive - fly))))
                    : RaySignShape.Blend(Cursor(right), name[i], RaySignShape.Smooth((progress - arrive) / (1 - arrive)));
            // A ray leaves early enough to lie down just when the cursor has passed its place.
            var place = (name[i].X - left) / (right - left);
            return RaySignShape.Blend(ray, name[i], RaySignShape.Smooth((progress - .04 - .5 * place) / .3));
        }).ToArray();
    }
}
