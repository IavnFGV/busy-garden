namespace BusyGarden.Motion;

using BusyGarden.Motion.Data;

public readonly record struct FlightBox(double X, double Y, double Width, double Height);
public readonly record struct FlightFrame(FlightBox Window, FlightBox Sign, double WindowOpacity);

public static class FlightMotion
{
    public const double SignLift = 32;

    public static FlightFrame At(FlightBox row, FlightBox window, FlightBox target, double progress, FlightBox? sourceSign = null, RayMotion? policy = null)
    {
        var t = policy?.Allows(RayRole.Morph) == false ? 1 : Math.Clamp(progress, 0, 1);
        var eased = MotionEase.At("flight", t);
        var sign = Between(sourceSign ?? row, target, eased);
        sign = sign with { Y = sign.Y - SignLift * Math.Sin(Math.PI * eased) };
        return new(Between(row, window, eased), sign, Math.Min(1, t * 4));
    }

    public static FlightBox IconIn(FlightBox button)
    {
        var size = Math.Min(button.Width, button.Height);
        return new(button.X, button.Y + (button.Height - size) / 2, size, size);
    }

    public static double MenuMorph(double progress) => Math.Clamp(progress * 2, 0, 1);

    public static (bool Landing, double Morph) IconToIcon(double progress, bool same) =>
        same ? (true, 0) : progress < .5 ? (false, MenuMorph(progress)) : (true, MenuMorph(1 - progress));

    public static FlightBox Between(FlightBox a, FlightBox b, double t) => new(
        Mix(a.X, b.X, t), Mix(a.Y, b.Y, t), Mix(a.Width, b.Width, t), Mix(a.Height, b.Height, t));

    public static double Mix(double a, double b, double t) => a + (b - a) * t;
}

public static class FlightPreparation
{
    public static long LifetimeMilliseconds => (long)(Timings.Get("flight-preparation").Seconds * 1000);
    public static bool IsFresh(long preparedAt, long now) => now >= preparedAt && now - preparedAt < LifetimeMilliseconds;
}
