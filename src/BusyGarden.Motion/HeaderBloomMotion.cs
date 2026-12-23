using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>The flower in the header under the mouse goes by the table SG: the turns of its life one after another, the next visit starts with the next turn.</summary>
public sealed class HeaderBloomMotion(Flower flower, int count, RayMotion policy)
{
    private readonly HeroMotion hero = new(MotionHeroes.Get("SG"), "дома", policy);
    private readonly IReadOnlyList<SignTurn> turns = FlowerLife.Of(flower).SignTurns;
    private bool hovered;
    private int turn = -1;
    private double changed;
    private RayStroke[] left = []; // What was seen when the mouse came or went.

    public void Hover(bool value, double now)
    {
        if (value == hovered) return;
        left = Frame(now);
        hovered = value;
        changed = now;
        if (turns.Count > 0 && hero.Dispatch("U", value ? "sign.on" : "sign.off", now) && value) turn++;
    }

    public bool Moving(double now)
    {
        if (!policy.Allows(RayRole.Wave)) return false;
        Advance(now);
        return hero.State != "дома";
    }

    private void Advance(double now)
    {
        var steps = hero.Advance(now);
        if (hero.State == "живёт") turn += steps;
    }

    public RayStroke[] Frame(double now)
    {
        var home = RaySignShape.Of(flower, count);
        if (!policy.Allows(RayRole.Wave)) return home;
        Advance(now);
        if (hero.State == "дома") return home;
        var target = hero.State == "живёт" ? turns[turn % turns.Count](flower, count, now - hero.Entered) : home;
        var part = (now - changed) / Timings.Get("hover").Seconds;
        return part < 1 ? SignMorph.Frame(left, target, part, policy, "hover") : target;
    }
}
