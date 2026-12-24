using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>The flower in the header under the mouse goes by the table SG: the turns of its life one after another, the next visit starts with the next turn.</summary>
public sealed class HeaderBloomMotion(Flower flower, int count, RayMotion policy)
{
    private readonly Sign hero = new(FlowerLife.Of(flower), policy);
    private bool hovered;
    private double changed;
    private RayStroke[] left = []; // What was seen when the mouse came or went.

    public void Hover(bool value, double now)
    {
        if (value == hovered) return;
        left = Frame(now);
        hovered = value;
        changed = now;
        if (hero.Turns.Count > 0) hero.Dispatch("U", value ? "sign.on" : "sign.off", now);
    }

    public bool Moving(double now)
    {
        if (!policy.Allows(RayRole.Wave)) return false;
        hero.Advance(now);
        return hero.State != "дома";
    }

    public RayStroke[] Frame(double now)
    {
        var home = RaySignShape.Of(flower, count);
        if (!policy.Allows(RayRole.Wave)) return home;
        hero.Advance(now);
        if (hero.State == "дома") return home;
        var target = hero.State == "живёт" ? hero.Turns[hero.Turn](flower, count, now - hero.Entered) : home;
        var part = (now - changed) / Timings.Get("hover").Seconds;
        if (part >= 1 || !policy.Allows(RayRole.Morph)) return target;
        // Rays that have left the flower have no pair: they only fade.
        var (own, seen) = (home.Length, MotionEase.At("hover", part));
        return [.. SignMorph.Frame(left[..own], target[..own], part, policy, "hover"),
            .. target[own..].Select(ray => ray with { Opacity = ray.Opacity * seen }), .. left[own..].Select(ray => ray with { Opacity = ray.Opacity * (1 - seen) })];
    }

    private sealed class Sign(FlowerLife life, RayMotion policy) : HeroMotion(MotionHeroes.Get("SG"), "дома", policy)
    {
        public IReadOnlyList<SignTurn> Turns { get; } = life.SignTurns;
        public int Turn { get; private set; } = -1;

        protected override string? Starts(MotionTransition transition)
        {
            if (transition.To != "живёт") return base.Starts(transition);
            Turn = (Turn + 1) % Turns.Count;
            return life.SignTiming(Turn);
        }
    }
}
