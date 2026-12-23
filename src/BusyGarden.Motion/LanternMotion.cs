using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>What a program shows with its lantern at a moment.</summary>
public readonly record struct LanternScene(LanternPose Pose)
{
    /// <summary>Null when nothing is being downloaded.</summary>
    public LanternLoading? Loading { get; init; }
}

/// <summary>The lantern of a program shows its work: the poses come from the tables of the program. Every sign with it shows the same.</summary>
public interface ILanternStage
{
    LanternScene At(double now);
    bool Moving(double now);

    /// <summary>Something has begun: the signs start to ask for frames.</summary>
    event Action? Changed;
}

/// <summary>The lantern under the mouse goes by the table SG. In turn it sways, its light runs along the veins and the berry looks out of the husk.</summary>
public sealed class LanternHover(RayMotion policy)
{
    private static readonly Dictionary<string, double> Poses = new() { ["дома"] = 0, ["живёт"] = 1, ["возвращается"] = 0 };
    private readonly PoseMotion<double> hero = new(MotionHeroes.Get("SG"), "дома", Poses, RaySignShape.Mix, policy);
    private bool hovered;
    private int turn = -1;
    private double started = double.NaN;
    private (double Seconds, double Strength) last;

    public void Hover(bool value, double now)
    {
        if (value == hovered) return;
        hovered = value;
        hero.Send("U", value ? "sign.on" : "sign.off", now);
        Count();
    }

    public bool Moving(double now) => policy.Allows(RayRole.Wave) && hero.Moving(now);

    public LanternPose At(LanternPose pose, double now)
    {
        if (!policy.Allows(RayRole.Wave)) return pose;
        var share = hero.At(now);
        Count();
        if (hero.State == "дома" || pose.Turn != LanternTurn.None) return pose;
        if (hero.State == "живёт") last = LanternLife.Strength(now - hero.Entered, "header-life");
        return pose with { Turn = (LanternTurn)(1 + turn % 3), Seconds = last.Seconds, Strength = last.Strength * (hero.State == "живёт" ? 1 : share) };
    }

    private void Count()
    {
        if (hero.State != "живёт" || hero.Entered == started) return;
        started = hero.Entered;
        turn++;
    }
}

internal static class LanternLife
{
    // A turn grows and fades, or it would begin with a jerk.
    public static (double Seconds, double Strength) Strength(double seconds, string life) =>
        (seconds, MotionEase.At("flight", Math.Min(seconds, Timings.Get(life).Seconds - seconds) / Timings.Get("flight").Seconds));
}

/// <summary>An icon under the mouse becomes the lantern by the same table IH as in any flower.</summary>
public sealed class LanternIcon(Lantern lantern, RayIcon icon, RayMotion policy)
{
    private static readonly Dictionary<string, double> Poses = new()
    {
        ["дома"] = 0, ["превращается"] = 1, ["в цветке"] = 1, ["возвращается"] = 0, ["встряхивается"] = 0, ["ждёт"] = 0, ["распадается"] = 0,
    };
    private readonly PoseMotion<double> hero = new(MotionHeroes.Get("IH"), "дома", Poses, RaySignShape.Mix, policy);
    private bool hovered;
    private (double Seconds, double Strength) last;

    public void Hover(bool value, double now)
    {
        value &= icon.Blooms;
        if (value == hovered) return;
        hovered = value;
        hero.Send("U", value ? "sign.on" : "sign.off", now);
    }

    public bool Moving(double now) => hero.Moving(now);

    /// <summary>How much of a lantern it is: 0 has the color of the text, 1 the colors of the flower. Turn is in radians.</summary>
    public (LanternPicture Picture, double Share, double Turn) At(double now, double size)
    {
        var share = policy.Allows(RayRole.Morph) ? Math.Clamp(hero.At(now), 0, 1) : 0;
        if (hero.State == "в цветке") last = LanternLife.Strength(now - hero.Entered, "lap");
        else if (share is <= 0 or >= 1) last = default;
        var pose = last.Strength > 0 && policy.Allows(RayRole.Wave)
            ? LanternPose.Lit with { Turn = LanternTurn.Glow, Seconds = last.Seconds, Strength = last.Strength * share } : LanternPose.Lit;
        var turn = hero.State == "встряхивается" ? MotionEase.At("shake", hero.Progress(now)) * .035 : 0;
        return (lantern.Icon(icon, share, pose, size), share, turn);
    }
}

/// <summary>The lantern shows whether the program works, by the table LT. The berry falls out of the husk and goes out; a magnet pulls it back and it kindles.</summary>
public sealed class LanternState : ILanternStage
{
    private const double Wide = .85;
    private static readonly Dictionary<string, LanternPose> Poses = new()
    {
        ["горит"] = LanternPose.Lit, ["раскрывается"] = new(Wide, 0, 1), ["падает"] = new(Wide, 1, .9), ["прыгает"] = new(Wide, 1, .35),
        ["прикрывается"] = LanternPose.Out, ["погас"] = LanternPose.Out, ["поднимается"] = new(Wide, 0, .5), ["закрывается"] = new(0, 0, .6),
        ["разгорается"] = LanternPose.Lit, ["вздрагивает"] = LanternPose.Out,
    };

    // A ball of glass: every hop is shorter, and its height goes as the square of its time.
    private static readonly double[] Hops = [.54, .29, .17];
    private readonly PoseMotion<LanternPose> hero;

    public LanternState(bool on, RayMotion policy) => hero = new(MotionHeroes.Get("LT"), on ? "горит" : "погас", Poses, LanternPose.Mix, policy, Way);

    public event Action? Changed;

    public string State => hero.State;

    /// <summary>The program works or has stopped. In the middle of a way it turns back from what is seen.</summary>
    public void Work(bool on, double now) => Send(on ? "work.on" : "work.off", now);

    /// <summary>It was asked to work and could not.</summary>
    public void Failed(double now) => Send("work.failed", now);

    public LanternScene At(double now) => new(hero.At(now));
    public bool Moving(double now) => hero.Moving(now);

    private void Send(string name, double now)
    {
        if (hero.Send("W", name, now)) Changed?.Invoke();
    }

    private static LanternPose Way(PoseMotion<LanternPose> hero, LanternPose pose, double t)
    {
        if (t >= 1) return pose;
        switch (hero.State)
        {
            case "поднимается": // It trembles in its place before the magnet wins.
                var free = RaySignShape.Smooth(Math.Min(1, t * 4)) * (1 - t) * hero.From.Berry;
                return pose with { Open = RaySignShape.Mix(hero.From.Open, Wide, RaySignShape.Smooth(Math.Min(1, t * 3))), Aside = pose.Aside + .022 * Math.Sin(t * 75) * free };
            case "прыгает":
                var (height, since) = Hop(t);
                return pose with { Berry = 1 - height, Aside = .06 * Math.Sin(t * 8) * (1 - t), Light = pose.Light * (1 - .55 * Math.Exp(-since / .05)) };
            case "закрывается":
                var kick = .01 * MotionEase.At("shake", t);
                return pose with { Hop = pose.Hop + kick, Y = pose.Y - kick };
            case "вздрагивает":
                var shake = MotionEase.At("shake", t);
                return pose with { Hop = .16 * shake, X = .05 * shake };
            default: return pose;
        }
    }

    private static (double Height, double Since) Hop(double t)
    {
        var k = 0;
        while (k < Hops.Length - 1 && t > Hops[k]) t -= Hops[k++];
        var part = Math.Clamp(t / Hops[k], 0, 1);
        return (.21 * Math.Pow(Hops[k] / Hops[0], 2) * 4 * part * (1 - part), t);
    }
}

/// <summary>The lantern in the header does what the program does, and turns by one rib when another page is shown: the table LK.</summary>
public sealed class LanternHeader : ILanternStage
{
    private static readonly Dictionary<string, double> Poses = new() { ["стоит"] = 0, ["поворачивается"] = 1 };
    private readonly PoseMotion<double> hero;
    private readonly ILanternStage work;

    public LanternHeader(ILanternStage work, RayMotion policy)
    {
        (this.work, hero) = (work, new(MotionHeroes.Get("LK"), "стоит", Poses, RaySignShape.Mix, policy));
        work.Changed += () => Changed?.Invoke();
    }

    public event Action? Changed;

    public void PageChosen(double now)
    {
        if (hero.Send("U", "page.chosen", now)) Changed?.Invoke();
    }

    public LanternScene At(double now)
    {
        var (scene, spin) = (work.At(now), hero.At(now));
        // An open husk has nowhere to turn: its leaves stand apart.
        return hero.State == "поворачивается" && scene.Pose.Open == 0 ? scene with { Pose = scene.Pose with { Spin = spin } } : scene;
    }

    public bool Moving(double now) => work.Moving(now) || hero.Moving(now);
}

/// <summary>An update by the table UP: the lantern folds into an arrow and there is as much gold as has been downloaded. The two drawings take turns.</summary>
public sealed class LanternUpdate : ILanternStage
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
    private double goal, shown, last, swapAt;

    public LanternUpdate(RayMotion policy) => (this.policy, hero) = (policy, new(MotionHeroes.Get("UP"), "дома", Poses, Look.Mix, policy));

    public event Action? Changed;

    public string State => hero.State;

    public void Check(double now) => Send("U", "check.asked", now);

    /// <summary>The answer: there is a new version, there is none, or null when nobody has answered.</summary>
    public void Answer(bool? found, double now) => Send("W", found switch { true => "version.found", false => "version.none", _ => "check.failed" }, now);

    public void Download(double now)
    {
        if (hero.State is not ("есть" or "сбой")) return;
        (goal, shown, last) = (0, 0, now);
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
        else if (hero.State == "проверяет") pose = pose with { Turn = LanternTurn.Sway, Seconds = progress * Timings.Get("lap").Seconds, Strength = 1 };
        else if (hero.State == "сбой" && progress < 1) pose = pose with { X = .06 * MotionEase.At("shake", progress) };
        if (look.Load <= 0) return new(pose);
        var swap = hero.State == "меняет рисунок" ? MotionEase.At("morph", progress) : 1;
        return new(pose) { Loading = new(look.Load, look.Light, shown, kind, !still && hero.State == "качает" ? progress : null, was, swap) };
    }

    public bool Moving(double now) => hero.Moving(now);
}
