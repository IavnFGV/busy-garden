using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

/// <summary>The flower turns into its name and back. Turned round in the middle, it goes on from where it is.</summary>
public sealed class NameMotion
{
    private readonly RayMotion policy;
    private readonly FlowerLife life;
    private readonly RayStroke[] home, name;
    private readonly RaySignMotion straight;
    private bool folded;
    private double from, entered;

    /// <param name="folded">What stands here now: the flower or the name.</param>
    public NameMotion(Flower flower, int count, RayStroke[] name, bool folded, RayMotion policy)
    {
        (this.policy, this.name, this.folded, life, home) = (policy, name, folded, FlowerLife.Of(flower), RaySignShape.Of(flower, count));
        from = folded ? 0 : 1;
        entered = double.NegativeInfinity;
        straight = new RaySignMotion(flower, count, policy);
        if (!folded) straight.Set(name, double.NegativeInfinity);
    }

    public void Turn(bool toFlower, double now)
    {
        if (folded == toFlower) return;
        from = Written(now);
        (folded, entered) = (toFlower, now);
        if (life.NameSeconds <= 0) straight.Set(toFlower ? home : name, now);
    }

    private double Written(double now) => !policy.Allows(RayRole.Morph) ? folded ? 0 : 1
        : Math.Clamp(from + (folded ? -1 : 1) * (now - entered) / Math.Max(1e-9, life.NameSeconds), 0, 1);

    public RayStroke[] Frame(double now) => life.NameSeconds <= 0 ? straight.Frame(now)
        : Written(now) is var p && p <= 0 ? home : p >= 1 ? name : life.Write(home, name, p);

    public bool Moving(double now) => life.NameSeconds <= 0 ? straight.Moving(now)
        : policy.Allows(RayRole.Morph) && Written(now) != (folded ? 0 : 1);
}
