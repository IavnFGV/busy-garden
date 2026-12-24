using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>The eye of a program shows its work. Every sign with it shows the same.</summary>
public interface IEyeStage
{
    EyePose At(double now);
    bool Moving(double now);

    /// <summary>Something has begun: the signs start to ask for frames.</summary>
    event Action? Changed;
}

/// <summary>An icon under the mouse becomes the flower by the same table IH as in any other: it looks to the sides, blinks and comes back.</summary>
public sealed class EyeIcon(Flower flower, RayIcon icon, RayMotion policy)
{
    private readonly record struct Stand(double Share, EyePose Pose, double Turn = 0)
    {
        public static Stand Mix(Stand a, Stand b, double p) => new(RaySignShape.Mix(a.Share, b.Share, p), EyePose.Mix(a.Pose, b.Pose, p), RaySignShape.Mix(a.Turn, b.Turn, p));
    }

    private static readonly Stand Icon = new(0, EyePose.Calm), Bloom = new(1, EyePose.Calm);
    private static readonly Dictionary<string, Stand> Poses = new()
    {
        ["дома"] = Icon, ["превращается"] = Bloom, ["в цветке"] = Bloom, ["возвращается"] = Icon, ["встряхивается"] = Icon, ["ждёт"] = Icon, ["распадается"] = Icon,
    };
    private readonly Eye eye = Eye.Of(flower)!;
    private readonly PoseMotion<Stand> hero = new(MotionHeroes.Get("IH"), "дома", Poses, Stand.Mix, policy, (hero, stand, t) => hero.State switch
    {
        "в цветке" when policy.Allows(RayRole.Wave) => stand with { Pose = EyebrightLife.Glance(flower, t) },
        "встряхивается" => stand with { Turn = MotionEase.At("shake", t) },
        _ => stand,
    });
    private bool hovered;

    public void Hover(bool value, double now)
    {
        value &= icon.Blooms;
        if (value == hovered) return;
        hovered = value;
        hero.Send("U", value ? "sign.on" : "sign.off", now);
    }

    public bool Moving(double now) => hero.Moving(now);

    /// <summary>Turn is in degrees, around the middle.</summary>
    public (EyePicture Picture, double Turn) At(double now, double size)
    {
        var stand = policy.Allows(RayRole.Morph) ? hero.At(now) : Icon;
        return (eye.Icon(icon, stand.Share, stand.Pose, size), stand.Turn);
    }
}

/// <summary>The flower in the header under the mouse goes by the table SG: it looks around, next time it dozes off and wakes. Then it does again what the program does.</summary>
public sealed class EyeHover(Flower flower, RayMotion policy)
{
    private readonly Sign hero = new(policy);
    private bool hovered;
    private double changed;
    private EyePose left = EyePose.Calm; // What was seen when the mouse came or went.

    /// <param name="work">What the program shows now.</param>
    public void Hover(bool value, EyePose work, double now)
    {
        if (value == hovered) return;
        left = At(work, now);
        (hovered, changed) = (value, now);
        hero.Dispatch("U", value ? "sign.on" : "sign.off", now);
    }

    public bool Moving(double now)
    {
        if (!policy.Allows(RayRole.Wave)) return false;
        hero.Advance(now);
        return hero.State != "дома";
    }

    public EyePose At(EyePose work, double now)
    {
        if (!policy.Allows(RayRole.Wave)) return work;
        hero.Advance(now);
        if (hero.State == "дома") return work;
        var seen = MotionEase.At("hover", (now - changed) / Timings.Get("hover").Seconds);
        if (hero.State != "живёт") return EyePose.Mix(left, work, seen);
        // Its life begins with the open eye; what was seen instead fades out of it.
        var life = EyebrightLife.Turn(flower, hero.Turn, hero.Progress(now));
        var rest = 1 - seen;
        return new(life.Open + (left.Open - 1) * rest, life.X + left.X * rest, life.Y + left.Y * rest);
    }

    private sealed class Sign(RayMotion policy) : HeroMotion(MotionHeroes.Get("SG"), "дома", policy)
    {
        public int Turn { get; private set; } = -1;

        protected override string? Starts(MotionTransition transition)
        {
            if (transition.To == "живёт") Turn++;
            return base.Starts(transition);
        }
    }
}

/// <summary>
/// The eye over a list of things that may wait for the user, by the table OC. Nobody waits: it dozes. Somebody does: it looks there, and blinks when one more comes.
/// By itself it never blinks.
/// </summary>
public sealed class EyeState : IEyeStage
{
    private readonly HeroMotion hero;
    private readonly RayMotion policy;
    private readonly EyePose drowsy;
    private readonly Func<string, (double X, double Y)>? towards;
    private readonly List<string> waiting = [];
    private EyePose from, to;

    /// <param name="towards">The way from the eye to the place of one of them, of any length. Asked at the moment of an event, so the place must be there already.
    /// Without it the eye looks straight ahead, as near the clock.</param>
    /// <param name="waiting">Those who wait from the start, the longest first: the eye is open at once.</param>
    public EyeState(Flower flower, RayMotion policy, Func<string, (double X, double Y)>? towards = null, IEnumerable<string>? waiting = null)
    {
        (this.policy, this.towards, drowsy) = (policy, towards, Eye.Of(flower)!.Drowsy);
        this.waiting.AddRange((waiting ?? []).Distinct());
        Seen = this.waiting.FirstOrDefault();
        hero = new(MotionHeroes.Get("OC"), Seen == null ? "дремлет" : "смотрит", policy);
        from = to = Look();
    }

    public event Action? Changed;

    public string State => hero.State;

    /// <summary>Whom it looks at. Null when it dozes.</summary>
    public string? Seen { get; private set; }

    /// <summary>All who wait, the longest first.</summary>
    public IReadOnlyList<string> Waiting => waiting;

    /// <summary>One more waits for the user: the eye turns to it.</summary>
    public void Waits(string id, double now)
    {
        if (waiting.Contains(id)) return;
        waiting.Add(id);
        Send("chat.waits", id, now);
    }

    /// <summary>It waits no more: the eye turns to the one that has waited longest, or dozes off.</summary>
    public void Answered(string id, double now)
    {
        if (!waiting.Remove(id)) return;
        if (waiting.Count > 0) Send("chat.answered", waiting[0], now);
        else Send("chats.quiet", null, now);
    }

    public EyePose At(double now)
    {
        if (!policy.Allows(RayRole.Morph))
        {
            hero.Settle(now);
            return to;
        }
        if (hero.State == "моргает" && hero.Progress(now) is < 1 and var t)
        {
            // Down faster than up.
            var shut = to with { Open = 0 };
            return t < .4 ? EyePose.Mix(from, shut, RaySignShape.Smooth(t / .4)) : EyePose.Mix(shut, to, RaySignShape.Smooth((t - .4) / .6));
        }
        hero.Advance(now);
        return hero.Timing is { } timing && hero.Progress(now) < 1 ? EyePose.Mix(from, to, MotionEase.At(timing, hero.Progress(now))) : to;
    }

    public bool Moving(double now)
    {
        if (!policy.Allows(RayRole.Morph)) return false;
        hero.Advance(now);
        return hero.Progress(now) < 1;
    }

    private void Send(string name, string? id, double now)
    {
        var seen = At(now);
        if (!hero.Dispatch("W", name, now)) return;
        (from, Seen) = (seen, id);
        to = Look();
        if (!policy.Allows(RayRole.Morph)) hero.Settle(now);
        Changed?.Invoke();
    }

    private EyePose Look()
    {
        if (Seen == null) return drowsy;
        var (x, y) = towards?.Invoke(Seen) ?? default;
        var far = Math.Sqrt(x * x + y * y);
        return far > 0 && double.IsFinite(far) ? new(1, x / far, y / far) : EyePose.Calm;
    }
}
