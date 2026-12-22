using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

/// <summary>The flower in the header under the mouse: the turns of its life go one after another, the next visit starts with the next turn.</summary>
public sealed class HeaderBloomMotion(Flower flower, int count, RayMotion policy)
{
    private bool hovered;
    private double entered;
    private int first;
    private RayStroke[]? previous;
    private readonly IReadOnlyList<SignTurn> turns = FlowerLife.Of(flower).SignTurns;
    public void Hover(bool value, double now)
    {
        if (value == hovered) return;
        previous = Frame(now);
        if (!value && turns.Count > 0) first = (At(now).Turn + 1) % turns.Count;
        hovered = value;
        entered = now;
    }
    public bool Moving(double now) => policy.Allows(RayRole.Wave) &&
        (hovered ? turns.Count > 0 : previous != null && now - entered < Timings.Get("hover").Seconds);

    private (int Turn, double Seconds) At(double now)
    {
        var left = Math.Max(0, now - entered) % turns.Sum(turn => turn.Seconds);
        var turn = first;
        while (left >= turns[turn].Seconds)
        {
            left -= turns[turn].Seconds;
            turn = (turn + 1) % turns.Count;
        }
        return (turn, left);
    }

    public RayStroke[] Frame(double now)
    {
        var home = RaySignShape.Of(flower, count);
        if (!policy.Allows(RayRole.Wave)) return home;
        var elapsed = Math.Max(0, now - entered);
        var transition = Timings.Get("hover").Seconds;
        if (!hovered)
            return previous == null ? home : SignMorph.Frame(previous, home, elapsed / transition, policy, "hover");
        if (turns.Count == 0) return home;
        var (turn, seconds) = At(now);
        var target = turns[turn].Frame(flower, count, seconds);
        return elapsed < transition && previous != null
            ? SignMorph.Frame(previous, target, elapsed / transition, policy, "hover") : target;
    }
}
