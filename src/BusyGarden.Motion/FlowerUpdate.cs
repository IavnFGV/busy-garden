using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>
/// An update by the table UP, for every flower. The lantern folds into an arrow and there is as much gold as has been downloaded; its two drawings take turns.
/// Any other flower does it in its own way, see FlowerLife.Loading and EyebrightLife.Drops. One without a way of its own gathers into its icon of an update:
/// the hero is the arrow, the ring around it is colored as far as the file is there.
/// </summary>
public sealed class FlowerUpdate : ILanternStage
{
    private readonly record struct Look(double Light, double Load)
    {
        public static Look Mix(Look a, Look b, double p) => new(RaySignShape.Mix(a.Light, b.Light, p), RaySignShape.Mix(a.Load, b.Load, p));
    }

    private static readonly Dictionary<string, Look> Poses = new()
    {
        ["дома"] = new(.55, 0), ["проверяет"] = new(.55, 0), ["есть"] = new(1, 0), ["перестраивается"] = new(1, 1), ["качает"] = new(1, 1),
        ["меняет рисунок"] = new(1, 1), ["собирается"] = new(1, 0), ["готово"] = new(1, 0), ["сбой"] = new(0, 0),
    };
    private readonly PoseMotion<Look> hero;
    private readonly RayMotion policy;
    private LanternDownload kind = LanternDownload.Arrow, was, first = LanternDownload.Arrow;
    private double goal, shown, last, swapAt, looked, begun;

    public FlowerUpdate(RayMotion policy) => (this.policy, hero) = (policy, new(MotionHeroes.Get("UP"), "дома", Poses, Look.Mix, policy));

    public event Action? Changed;

    public string State => hero.State;

    public void Check(double now) => Send("U", "check.asked", now);

    /// <summary>The answer: there is a new version, there is none, or null when nobody has answered.</summary>
    public void Answer(bool? found, double now) => Send("W", found switch { true => "version.found", false => "version.none", _ => "check.failed" }, now);

    public void Download(double now)
    {
        if (hero.State is not ("есть" or "сбой")) return;
        (goal, shown, last, begun) = (0, 0, now, now);
        kind = was = first = Other(first); // Every download begins with the other drawing.
        swapAt = now + Timings.Get("morph").Seconds + Timings.Get("drawing-rest").Seconds;
        Send("U", "update.asked", now);
    }

    /// <summary>How much is downloaded, from 0 to 1.</summary>
    public void Share(double value, double now)
    {
        At(now);
        goal = Math.Clamp(value, 0, 1);
        Changed?.Invoke();
    }

    public void Cancelled(double now) => Send("U", "download.cancelled", now);
    public void Done(double now)
    {
        goal = 1;
        Send("W", "download.done", now);
    }

    public void Failed(double now) => Send("W", "download.failed", now);
    public void Restarted(double now) => Send("S", "app.restarted", now);

    private static LanternDownload Other(LanternDownload kind) => kind == LanternDownload.Ring ? LanternDownload.Arrow : LanternDownload.Ring;

    private void Send(string cause, string name, double now)
    {
        if (hero.Send(cause, name, now)) Changed?.Invoke();
    }

    public LanternScene At(double now)
    {
        var still = !policy.Allows(RayRole.Morph);
        // The gold follows the file softly: the news of it come in steps.
        shown = still || goal < shown ? goal : RaySignShape.Mix(shown, goal, 1 - Math.Exp(-9 * Math.Clamp(now - last, 0, .1)));
        last = now;
        if (!still && hero.State == "качает" && now > swapAt)
        {
            (was, kind) = (kind, Other(kind));
            swapAt = now + Timings.Get("morph").Seconds + Timings.Get("drawing-rest").Seconds;
            hero.Send("T", "drawing.next", now);
        }
        var look = hero.At(now);
        var progress = hero.Progress(now);
        var pose = LanternPose.Lit with { Light = look.Light };
        if (still) { }
        else if (hero.State == "проверяет") pose = pose with { Turn = LanternTurn.Sway, Seconds = looked = progress * Timings.Get("lap").Seconds, Strength = 1 };
        else if (hero.Row is "UP-3" or "UP-4" or "UP-5" && progress < 1) // The answer comes in the middle of a turn: it calms down and does not jump.
            pose = pose with { Turn = LanternTurn.Sway, Seconds = looked, Strength = 1 - RaySignShape.Smooth(progress), X = hero.State == "сбой" ? .06 * MotionEase.At("shake", progress) : 0 };
        if (look.Load <= 0) return new(pose);
        var swap = hero.State == "меняет рисунок" ? MotionEase.At("morph", progress) : 1;
        return new(pose) { Loading = new(look.Load, look.Light, shown, kind, !still && hero.State == "качает" ? progress : null, was, swap) { Time = still ? null : now - begun } };
    }

    public bool Moving(double now) => hero.Moving(now);
}
