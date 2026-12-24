using BusyGarden.Motion.Data;
namespace BusyGarden.Motion;

public enum RayTurn { Open, Roll, Wave }
public readonly record struct UnrollPlace(double X, double Cy, double Y, double Height, double Start, double Span, int Count, double Thin, double? Knob = null);
public sealed record UnrollFrame(RayStroke[] Rays, double[] U, RayStroke Stem, double Progress);
public static class RayUnroll
{
    public static double Seconds => Timings.Get("unroll").Seconds;
    public static double ContentShown(double raw) => MotionEase.At("morph", (raw - .9) / .1);
    public static UnrollFrame At(Flower flower, RayTurn mode, double raw, UnrollPlace place, double radius,
        Func<double, double> height, RayMotion? policy = null)
    {
        raw = policy?.Allows(RayRole.Morph) == false ? 1 : Math.Clamp(raw, 0, 1);
        var home = RaySignShape.Of(flower, place.Count);
        RayStroke Scale(RayStroke r) => r with { X = place.X + r.X * radius, Y = place.Cy + r.Y * radius,
            Half = r.Half * radius, Width = r.Width * radius, Bend = r.Bend * radius, Taper = r.Taper * radius };
        var slots = Enumerable.Range(0, place.Count).Select(i => (i + .5) / place.Count).ToArray();
        var rays = slots.Select((u, i) =>
        {
            var p = mode switch
            {
                RayTurn.Open => MotionEase.At("morph", raw),
                RayTurn.Roll => MotionEase.At("morph", (raw - .67 * u) / (1 - .67 * u)),
                _ => MotionEase.At("morph", (raw - .38 * u) / (1 - .38 * u))
            };
            var h = height(u);
            var dest = home[i] with { X = place.Start + place.Span * u, Y = place.Y - h, Angle = Math.PI / 2,
                Half = h, Width = place.Thin, Bend = 0, Taper = 0 };
            var source = Scale(home[i]);
            var ray = RaySignShape.Blend(source, dest, p);
            if (p <= 0 || p >= 1) return ray;

            // Flatten the circular path while preserving the original drawing at departure.
            var slot = u - .5;
            var a = Math.Tau * (1 - p) * slot;
            var distance = RaySignShape.Mix(Math.Tau * radius, place.Span, p) * slot;
            var dx = a == 0 ? distance : distance * Math.Sin(a) / a;
            var dy = a == 0 ? 0 : distance * 2 * Math.Pow(Math.Sin(a / 2), 2) / a;
            var initialX = radius * Math.Sin(Math.Tau * slot);
            var initialY = radius * (1 - Math.Cos(Math.Tau * slot));
            var straightX = RaySignShape.Mix(initialX, place.Span * slot, p);
            var straightY = initialY * (1 - p);
            return ray with
            {
                X = ray.X + dx - straightX,
                Y = ray.Y + dy - straightY - (mode == RayTurn.Wave ? 42 : 36) * Math.Sin(Math.PI * p)
            };
        }).ToArray();
        var stem = RaySignShape.Blend(Scale(home[^1]), home[^1] with { X = place.Knob ?? place.Start,
            Y = place.Y + 16.5, Angle = Math.PI / 2, Half = 3.5, Width = 4, Bend = 0, Taper = 0, Fan = 0 }, MotionEase.At("morph", raw));
        return new(rays, slots, stem, raw);
    }
}
