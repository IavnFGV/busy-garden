using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>
/// The outlines of a ray that a pen of one width cannot draw: a wedge or a fan of them. All outlines of a ray are one shape, filled where any of them is.
/// The same as rayShape in data/rays.js.
/// </summary>
public static class RayShape
{
    private const int Steps = 8, Cap = 6;

    public static bool Needed(RayStroke ray) => ray.Taper != 0 || ray.Fan != 0;

    /// <param name="least">No part is thinner.</param>
    public static (double X, double Y)[][] Of(RayStroke ray, double least = 0)
    {
        if (ray.Fan == 0 || ray.Blades is not { } blades) return Ribbons(ray, least);
        // On the way to a line all blades close into it. Below zero the hero has come turned over, and its fan is turned back.
        var (open, side, k) = (Math.Abs(ray.Fan), ray.Fan < 0 ? -1 : 1, ray.Half);
        var (c, s) = (Math.Cos(ray.Angle), Math.Sin(ray.Angle));
        return blades.SelectMany(blade =>
        {
            var (x, y) = (open * side * blade.X * k, open * side * blade.Y * k);
            double Mix(double line, double own) => line + (own * k - line) * open;
            return Ribbons(ray with
            {
                X = ray.X + c * x - s * y, Y = ray.Y + s * x + c * y, Angle = ray.Angle + blade.Angle * open, Half = Mix(ray.Half, blade.Half), Width = Mix(ray.Width, blade.Width),
                Bend = Mix(ray.Bend, side * blade.Bend), Along = ray.Along * (1 - open), Across = ray.Across * (1 - open), Taper = Mix(ray.Taper, side * blade.Taper)
            }, least);
        }).ToArray();
    }

    private static (double X, double Y)[][] Ribbons(RayStroke ray, double least)
    {
        var (c, s) = (Math.Cos(ray.Angle), Math.Sin(ray.Angle));
        (double X, double Y, double Width) At(double t, double along, double across) =>
            (ray.X + c * along - s * across, ray.Y + s * along + c * across, Math.Max(least, ray.Width + ray.Taper * (t - .5)));
        if (ray.Along != 0 || ray.Across != 0)
        {
            var (from, corner, to) = (At(0, -ray.Half, 0), At(.5, ray.Along, ray.Across), At(1, ray.Half, 0));
            return [Ribbon([from, corner], ray.Angle), Ribbon([corner, to], ray.Angle)];
        }
        return [Ribbon(Enumerable.Range(0, Steps + 1).Select(i => (double)i / Steps).Select(t => At(t, (2 * t - 1) * ray.Half, 4 * t * (1 - t) * ray.Bend)).ToArray(), ray.Angle)];
    }

    // Along one side, around the end, back along the other side and around the start.
    private static (double X, double Y)[] Ribbon((double X, double Y, double Width)[] way, double angle)
    {
        double Way(int i)
        {
            var (a, b) = (way[Math.Max(0, i - 1)], way[Math.Min(way.Length - 1, i + 1)]);
            var (x, y) = (b.X - a.X, b.Y - a.Y);
            return Math.Abs(x) + Math.Abs(y) < 1e-12 ? angle : Math.Atan2(y, x);
        }
        (double X, double Y) Side(int i, double turn) => (way[i].X + Math.Cos(Way(i) + turn) * way[i].Width / 2, way[i].Y + Math.Sin(Way(i) + turn) * way[i].Width / 2);
        var last = way.Length - 1;
        return [.. Enumerable.Range(0, last + 1).Select(i => Side(i, -Math.PI / 2)), .. Enumerable.Range(1, Cap - 1).Select(j => Side(last, Math.PI * j / Cap - Math.PI / 2)),
            .. Enumerable.Range(0, last + 1).Select(i => Side(last - i, Math.PI / 2)), .. Enumerable.Range(1, Cap - 1).Select(j => Side(0, Math.PI * j / Cap + Math.PI / 2))];
    }
}
