using System.Text.Json;
using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

public sealed record MotionTransition(string Id, string From, string To, string Cause, string Event, string? Timing);
public sealed record MotionHeroDefinition(string Code, IReadOnlyList<string> States, IReadOnlyList<MotionTransition> Transitions)
{
    /// <summary>The table of a hero from the program itself: the states and what moves it between them. The rules are in style/motion.md.</summary>
    /// <param name="own">Names of times that only this program has.</param>
    public static MotionHeroDefinition Parse(string json, IEnumerable<string>? own = null) => DataFiles.Parse<MotionTable>("таблица героя", json).Hero(own);

    /// <summary>All heroes of a program from one file.</summary>
    public static IReadOnlyDictionary<string, MotionHeroDefinition> ParseAll(string json, IEnumerable<string>? own = null) =>
        DataFiles.Parse<MotionTable[]>("таблицы героев", json).Select(table => table.Hero(own)).ToDictionary(hero => hero.Code);

    internal MotionHeroDefinition Check(IEnumerable<string>? own = null)
    {
        var hero = this;
        void Need(bool right, string what) { if (!right) throw new InvalidDataException($"Герой «{hero.Code}»: {what}"); }
        foreach (var state in hero.States) Need(hero.Transitions.Any(t => t.From == state), $"из «{state}» нет выхода");
        foreach (var t in hero.Transitions)
        {
            Need(hero.States.Contains(t.From) && hero.States.Contains(t.To), $"{t.Id}: неизвестное состояние");
            Need(t.Cause != "" && t.Event != "", $"{t.Id}: нет причины");
            Need(hero.Transitions.Count(other => (other.From, other.Cause, other.Event) == (t.From, t.Cause, t.Event)) == 1, $"{t.Id}: из «{t.From}» по «{t.Event}» два пути");
            Need(t.Timing is null || Timings.All.ContainsKey(t.Timing) || own?.Contains(t.Timing) == true, $"{t.Id}: нет времени «{t.Timing}»");
        }
        return hero;
    }
}

/// <summary>A table as it is written in a file: a row may start from several states and say how it looks, so the words and the engine share one file.</summary>
internal sealed record MotionTable(string Code, string[] States, MotionTable.Row[] Transitions, string? Name = null, string? Where = null)
{
    internal sealed record Row(string Id, JsonElement From, string To, string Cause, string Event, string? Timing, string? View = null, string? Still = null)
    {
        internal IEnumerable<string> Starts => From.ValueKind == JsonValueKind.Array ? From.EnumerateArray().Select(from => from.GetString() ?? "") : [From.GetString() ?? ""];
    }

    internal MotionHeroDefinition Hero(IEnumerable<string>? own = null) =>
        new MotionHeroDefinition(Code, States, [.. Transitions.SelectMany(row => row.Starts.Select(from => new MotionTransition(row.Id, from, row.To, row.Cause, row.Event, row.Timing)))]).Check(own);
}

/// <summary>The heroes that every program has, from data/motion.json: IH is an icon under the mouse, SG the flower in the header, the others are parts of a window.</summary>
public static class MotionHeroes
{
    private static readonly Dictionary<string, MotionHeroDefinition> Known = DataFiles.Read<MotionTable[]>("motion.json").Select(table => table.Hero()).ToDictionary(hero => hero.Code);
    public static MotionHeroDefinition Get(string code) => Known.TryGetValue(code, out var hero) ? hero : throw new KeyNotFoundException($"data/motion.json: нет героя «{code}»");
    public static IReadOnlyCollection<string> All => Known.Keys;
}

public sealed record HeroFrame(string Code, string State, double Progress, double Position, string? TransitionId);

/// <param name="seconds">The program's own times by their names. A name that data/timings.json has always means the common time.</param>
public class HeroMotion(MotionHeroDefinition definition, string initial, RayMotion policy, Func<string, double>? seconds = null)
{
    public string State { get; private set; } = initial;
    public string? TransitionId { get; private set; }
    public double Entered { get; private set; }
    public double Duration { get; private set; }
    public double Position { get; set; }

    /// <summary>The name of the time of this state, null when it has none.</summary>
    public string? Timing { get; private set; }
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

    /// <summary>Without animation: at once the state where the motion ends. One that goes round stays where it is.</summary>
    public void Settle(double now)
    {
        var seen = new HashSet<string> { State };
        while (TransitionId != null && Dispatch("S", "motion.end", now) && seen.Add(State)) { }
    }

    /// <summary>Puts the hero into a state without a transition: work that has begun before the window opened or was broken off.</summary>
    /// <param name="timing">The name of the time that the state takes, null when it takes none.</param>
    public void Reconcile(string state, double now, string? timing = null)
    {
        if (!definition.States.Contains(state)) throw new ArgumentException($"Герой «{definition.Code}»: нет состояния «{state}»", nameof(state));
        Set(state, null, timing, now);
    }

    private bool Matches(string from) => from == State || (from.EndsWith(".*", StringComparison.Ordinal) && State.StartsWith(from[..^1], StringComparison.Ordinal));
    private void Enter(MotionTransition transition, double now) => Set(transition.To, transition.Id, Starts(transition), now);

    private void Set(string state, string? transition, string? timing, double now)
    {
        Duration = timing is null ? 0 : seconds is null || Timings.All.ContainsKey(timing) ? Timings.Get(timing).Seconds : seconds(timing); // First: a wrong name must not leave half of a state.
        (State, TransitionId, Timing, Entered) = (state, transition, timing, now);
    }

    /// <summary>A transition begins. Returns the name of its time: the one of the table, unless the hero has several lives.</summary>
    protected virtual string? Starts(MotionTransition transition) => transition.Timing;
}
