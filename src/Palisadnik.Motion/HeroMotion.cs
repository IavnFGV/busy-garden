using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

public sealed record MotionTransition(string Id, string From, string To, string Cause, string Event, string? Timing);
public sealed record MotionHeroDefinition(string Code, IReadOnlyList<string> States, IReadOnlyList<MotionTransition> Transitions)
{
    /// <summary>The table of a hero from the program itself: the states and what moves it between them. The rules are in style/motion.md.</summary>
    public static MotionHeroDefinition Parse(string json)
    {
        return DataFiles.Parse<MotionHeroDefinition>("таблица героя", json).Check();
    }

    internal MotionHeroDefinition Check()
    {
        var hero = this;
        void Need(bool right, string what) { if (!right) throw new InvalidDataException($"Герой «{hero.Code}»: {what}"); }
        foreach (var state in hero.States) Need(hero.Transitions.Any(t => t.From == state), $"из «{state}» нет выхода");
        foreach (var t in hero.Transitions)
        {
            Need(hero.States.Contains(t.From) && hero.States.Contains(t.To), $"{t.Id}: неизвестное состояние");
            Need(t.Cause != "" && t.Event != "", $"{t.Id}: нет причины");
            Need(t.Timing is null || Timings.All.ContainsKey(t.Timing), $"{t.Id}: нет времени «{t.Timing}»");
        }
        return hero;
    }
}

/// <summary>The heroes that every program has, from data/motion.json: IH is an icon under the mouse, SG the flower in the header.</summary>
public static class MotionHeroes
{
    private static readonly Dictionary<string, MotionHeroDefinition> Known = DataFiles.Read<MotionHeroDefinition[]>("motion.json").ToDictionary(hero => hero.Code, hero => hero.Check());
    public static MotionHeroDefinition Get(string code) => Known.TryGetValue(code, out var hero) ? hero : throw new KeyNotFoundException($"data/motion.json: нет героя «{code}»");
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
    /// <summary>Takes every S motion.end that is due, each at its own time and not at the time of the frame.</summary>
    /// <returns>How many there were.</returns>
    public int Advance(double now)
    {
        var steps = 0;
        // Without the Duration a table that goes round with no time in it would never end.
        while (policy.Allows(RayRole.Morph) && now >= LastEnd && (Duration > 0 || steps == 0) && Dispatch("S", "motion.end", LastEnd)) steps++;
        return steps;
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
