using BusyGarden.Motion.Data;
namespace BusyGarden.Motion;

public sealed class Breeze(RayMotion? policy = null)
{
    private const double FullSpeed = 900; // Points a second of a quick hand.
    private double lastX, lastY, movedAt = double.NegativeInfinity, steppedAt = double.NegativeInfinity;
    private double goal, level, direction, lean, time;

    public bool Blowing(double now) => policy?.Allows(RayRole.Wave) != false && now - movedAt < Timings.Get("breeze").Seconds;
    private double Target(double now) => Blowing(now) ? goal * Math.Pow(1 - (now - movedAt) / Timings.Get("breeze").Seconds, 2) : 0;

    public void Move(double x, double y, double reach, double now)
    {
        if (policy?.Allows(RayRole.Wave) == false) { Calm(); return; }
        double dx = x - lastX, dy = y - lastY, distance = Math.Sqrt(dx * dx + dy * dy);

        if (distance < .5) return;
        bool first = double.IsInfinity(movedAt);
        double speed = first ? 0 : distance / Math.Clamp(now - movedAt, Timings.Get("breeze-min-step").Seconds, Timings.Get("breeze-max-step").Seconds);
        (lastX, lastY) = (x, y);
        double power = Math.Clamp(reach, 0, 1) * Math.Pow(Math.Min(1, speed / FullSpeed), .5);
        goal = Math.Max(Target(now), power);
        if (Math.Abs(dx) > .5) direction = Math.Sign(dx);
        movedAt = goal > 0 ? now : first ? now - Timings.Get("breeze").Seconds : movedAt;
    }

    public void Advance(double now)
    {
        double dt = Math.Clamp(now - steppedAt, 0, Timings.Get("breeze-frame").Seconds);
        steppedAt = time = now;
        if (!Blowing(now)) { level = lean = 0; return; }
        level += (Target(now) - level) * (1 - Math.Exp(-dt / Timings.Get("breeze-level").Seconds));
        lean += (direction - lean) * (1 - Math.Exp(-dt / Timings.Get("breeze-lean").Seconds));
    }

    public void Calm()
    {
        goal = level = lean = 0;
        movedAt = double.NegativeInfinity;
    }


    public double At(double distance, double place, double radius)
    {
        if (policy?.Allows(RayRole.Wave) == false || level <= 0 || radius <= 0) return 0;
        double near = Math.Exp(-distance * distance / (radius * radius));
        double wave = .5 * lean + .4 * Math.Sin(time * Math.Tau * 1.9 - place * .045) + .1 * Math.Sin(time * 9 + place * 1.7);
        return level * near * wave;
    }
}
