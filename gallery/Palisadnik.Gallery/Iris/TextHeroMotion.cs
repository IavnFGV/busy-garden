using System.IO;
using Palisadnik.Motion;

namespace Palisadnik.Gallery.Iris;

public readonly record struct HeroPoint(double X, double Y);
public sealed record TextHeroFrame(HeroFrame Hero, HeroPoint Point, double WordFraction, bool Cursor, double PetalOpenness);
public sealed class TextHeroMotion(RayMotion policy)
{
    public static MotionHeroDefinition Table { get; } = Read();
    private readonly HeroMotion hero = new(Table, "дома", policy);
    private HeroPoint home, start, end, origin;
    public void Fix(HeroPoint home, HeroPoint start, HeroPoint end, double now)
    {
        var current = Frame(now).Point;
        origin = hero.State == "дома" ? home : current;
        this.home = home;
        this.start = start;
        this.end = end;
        hero.Dispatch("W", "text.fixed", now);
    }
    public TextHeroFrame Frame(double now)
    {
        while (hero.State != "дома" && hero.Complete(now))
        {
            var next = hero.LastEnd;
            if (!hero.Dispatch("S", "motion.end", next)) break;
        }
        var active = policy.Allows(RayRole.Morph);
        var p = hero.Progress(now);
        var state = hero.State;
        HeroPoint Mix(HeroPoint a, HeroPoint b, double fraction) => new(RaySignShape.Mix(a.X,b.X,fraction),RaySignShape.Mix(a.Y,b.Y,fraction));
        var point = state switch
        {
            "летит" => Mix(origin, start, MotionEase.At("flight", p)),
            "работает" => Mix(start, end, MotionEase.At("hero-run", p)),
            "возвращается" => Mix(end, home, MotionEase.At("flight", p)),
            _ => home
        };
        var fraction = state == "летит" && active ? 0 : state == "работает" ? MotionEase.At("hero-run", p) : 1;
        var openness = state switch
        {
            "летит" => 1 - MotionEase.At("flight", p),
            "дома" => hero.TransitionId == "TI-4" ? MotionEase.At("hover", p) : 1,
            _ => 0
        };
        return new(hero.Frame(now), point, fraction, state == "работает", openness);
    }

    private static MotionHeroDefinition Read()
    {
        using var file = new StreamReader(typeof(TextHeroMotion).Assembly.GetManifestResourceStream("iris-hero.json")!);
        return MotionHeroDefinition.Parse(file.ReadToEnd());
    }
}
