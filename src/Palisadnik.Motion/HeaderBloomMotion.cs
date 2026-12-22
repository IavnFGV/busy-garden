using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

public enum HeaderBloomKind { Circle, Wind }

public sealed class HeaderBloomMotion(Flower flower, int count, RayMotion policy)
{
    private bool hovered;
    private double entered;
    private RayStroke[]? previous;
    public void Hover(bool value, double now)
    {
        if (value == hovered) return;
        previous = Frame(now);
        hovered = value;
        entered = now;
    }
    public bool Moving(double now) => policy.Allows(RayRole.Wave) &&
        (hovered || previous != null && now - entered < Timings.Get("hover").Seconds);

    public RayStroke[] Frame(double now)
    {
        var home = RaySignShape.Of(flower, count);
        if (!policy.Allows(RayRole.Wave)) return home;
        var elapsed = Math.Max(0, now - entered);
        var transition = Timings.Get("hover").Seconds;
        if (!hovered)
            return previous == null ? home : SignMorph.Frame(previous, home, elapsed / transition, policy, "hover");
        var duration = Timings.Get("header-life").Seconds;
        var local = elapsed % duration;
        var strength = MotionEase.At("hover", Math.Min(local, duration - local) / transition);
        var target = (int)(elapsed / duration) % 2 == 0
            ? HeaderBloom.Circle(flower, count, local / Timings.Get("lap").Seconds, strength, policy)
            : HeaderBloom.Wind(flower, count, local, strength, policy);
        return elapsed < transition && previous != null
            ? SignMorph.Frame(previous, target, elapsed / transition, policy, "hover") : target;
    }
}
