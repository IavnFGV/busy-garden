using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

public sealed class HeaderBloomMotion(Flower flower, int count, RayMotion policy)
{
    private bool hovered;
    private double entered;
    private RayStroke[]? previous;
    private readonly FlowerLife life = FlowerLife.Of(flower);
    public void Hover(bool value, double now)
    {
        if (value == hovered) return;
        previous = Frame(now);
        hovered = value;
        entered = now;
    }
    public bool Moving(double now) => policy.Allows(RayRole.Wave) &&
        (hovered ? life.SignSeconds > 0 && (life.Repeats || now - entered < life.SignSeconds) : previous != null && now - entered < Timings.Get("hover").Seconds);

    public RayStroke[] Frame(double now)
    {
        var home = RaySignShape.Of(flower, count);
        if (!policy.Allows(RayRole.Wave)) return home;
        var elapsed = Math.Max(0, now - entered);
        var transition = Timings.Get("hover").Seconds;
        if (!hovered)
            return previous == null ? home : SignMorph.Frame(previous, home, elapsed / transition, policy, "hover");
        if (life.Repeats && life.SignSeconds > 0) elapsed %= life.SignSeconds;
        var target = elapsed < life.SignSeconds ? life.InSign(flower, count, elapsed) : home;
        return now - entered < transition && previous != null
            ? SignMorph.Frame(previous, target, elapsed / transition, policy, "hover") : target;
    }
}
