using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>
/// A hero with a pose for every state. It goes from what is seen now to the pose of the new state, by the time and the ease of the row of its table.
/// Animation switched off: at once the state where the motion ends.
/// </summary>
/// <param name="add">What the way between two poses needs besides them, a tremble for example. The next way starts from its result.</param>
public sealed class PoseMotion<T>(MotionHeroDefinition table, string initial, IReadOnlyDictionary<string, T> poses, Func<T, T, double, T> mix, RayMotion policy,
    Func<PoseMotion<T>, T, double, T>? add = null)
{
    private readonly HeroMotion hero = new(table, initial, policy);

    public string State => hero.State;
    public string? Row => hero.TransitionId;
    public double Entered => hero.Entered;

    /// <summary>What was seen when the state began.</summary>
    public T From { get; private set; } = poses[initial];

    /// <summary>The share of the time of this state, without an ease.</summary>
    public double Progress(double now) => hero.Progress(now);

    /// <summary>The program tells about an event. False when the table has no way for it from here.</summary>
    public bool Send(string cause, string name, double now)
    {
        var seen = At(now);
        if (!hero.Dispatch(cause, name, now)) return false;
        From = seen;
        if (!policy.Allows(RayRole.Morph)) hero.Settle(now);
        return true;
    }

    public T At(double now)
    {
        if (!policy.Allows(RayRole.Morph)) hero.Settle(now);
        else
            while (hero.Duration > 0 && now >= hero.LastEnd || hero.Duration == 0 && hero.TransitionId != null)
            {
                var (end, seen) = (hero.LastEnd, Seen(hero.LastEnd));
                if (!hero.Dispatch("S", "motion.end", end)) break;
                From = seen;
            }
        return Seen(now);
    }

    /// <summary>It is on its way, or its state goes on by itself.</summary>
    public bool Moving(double now)
    {
        if (!policy.Allows(RayRole.Morph)) return false;
        At(now);
        return hero.Progress(now) < 1;
    }

    private T Seen(double now)
    {
        var (to, p) = (poses[hero.State], hero.Progress(now));
        var ease = hero.Timing is not { } timing || Timings.Get(timing).Ease == Ease.Damped ? 1 : MotionEase.At(timing, p);
        var pose = ease >= 1 ? to : mix(From, to, ease);
        return add == null ? pose : add(this, pose, p);
    }
}
