using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>The petals of the forget-me-not are fans: a download opens them one after another, the pink one is the last. Under the mouse it is still calm.</summary>
public sealed class ForgetMeNotLife : FlowerLife
{
    private const int Petals = 5;
    private const double Closed = .12, Throat = .15;

    public override RayStroke[] Loading(Flower flower, int count, LanternLoading loading)
    {
        var home = RaySignShape.Of(flower, count);
        var hero = home.Single(ray => ray.Hero);
        var first = Math.Atan2(hero.X, -hero.Y);
        // An open fan waves a little, one after another.
        double Wave(int petal) => loading.Time is { } time ? .07 * loading.Load * Math.Sin(Math.Tau * (time / Timings.Get("lap").Seconds - petal / (double)Petals)) : 0;
        return [.. home.Select(ray =>
        {
            if (!ray.Hero && Math.Sqrt(ray.X * ray.X + ray.Y * ray.Y) < Throat) return ray;
            var angle = Math.Atan2(ray.X, -ray.Y);
            var place = (int)Math.Round((angle - first) / Math.Tau * Petals);
            var petal = ((place - 1) % Petals + Petals) % Petals; // Clockwise from the one after the pink.
            var opened = RaySignShape.Smooth(loading.Share * Petals - petal);
            var open = RaySignShape.Mix(1, RaySignShape.Mix(Closed, 1, opened) + Wave(petal) * opened, loading.Load);
            if (ray.Hero) return Lit(ray, opened, loading.Load) with { Fan = ray.Fan * open };
            var turn = (first + place * Math.Tau / Petals - angle) * (1 - open);
            var (sin, cos) = (Math.Sin(turn), Math.Cos(turn));
            return Lit(ray, opened, loading.Load) with { X = ray.X * cos - ray.Y * sin, Y = ray.X * sin + ray.Y * cos, Angle = ray.Angle + turn };
        })];
    }
}
