using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

public sealed record MotionTransition(string Id, string From, string To, string Cause, string Event, string? Timing);
public sealed record MotionHeroDefinition(string Code, IReadOnlyList<string> States, IReadOnlyList<MotionTransition> Transitions)
{
    public static IReadOnlyList<MotionHeroDefinition> All { get; } = DataFiles.Read<MotionHeroDefinition[]>("heroes.json");
    public static MotionHeroDefinition Get(string code) => All.Single(hero => hero.Code == code);
}
public sealed record HeroFrame(string Code, string State, double Progress, double Position, string? TransitionId);

public class HeroMotion(MotionHeroDefinition definition, string initial, RayMotion policy)
{
    public string State { get; private set; } = initial;
    public string? TransitionId { get; private set; }
    public double Entered { get; private set; }
    public double Duration { get; private set; }
    public double Position { get; set; }
    public double LastEnd => Entered + Duration;
    public bool Complete(double now) => Progress(now) >= 1;
    public double Progress(double now) => Duration == 0 || !policy.Allows(RayRole.Morph) ? 1 : Math.Clamp((now - Entered) / Duration, 0, 1);
    public HeroFrame Frame(double now) => new(definition.Code, State, Progress(now), Position, TransitionId);
    public void Take(int number, double now)
    {
        var transition = definition.Transitions.Single(t => t.Id == $"{definition.Code}-{number}" && Matches(t.From));
        Enter(transition, now);
    }
    public bool Dispatch(string cause, string eventName, double now)
    {
        var transition = definition.Transitions.SingleOrDefault(t => Matches(t.From) && t.Cause == cause && t.Event == eventName);
        if (transition is null) return false;
        Enter(transition, now);
        return true;
    }
    private bool Matches(string from) => from == State || (from.EndsWith(".*", StringComparison.Ordinal) && State.StartsWith(from[..^1], StringComparison.Ordinal));
    private void Enter(MotionTransition transition, double now)
    {
        State = transition.To;
        TransitionId = transition.Id;
        Entered = now;
        Duration = transition.Timing is null ? 0 : Timings.Get(transition.Timing).Seconds;
    }
}

public readonly record struct HeroPoint(double X, double Y);
public sealed record TextHeroFrame(HeroFrame Hero, HeroPoint Point, double WordFraction, bool Cursor, double PetalOpenness);
public sealed class TextHeroMotion(RayMotion policy)
{
    private readonly HeroMotion hero = new(MotionHeroDefinition.Get("TI"), "дома", policy);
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
}
