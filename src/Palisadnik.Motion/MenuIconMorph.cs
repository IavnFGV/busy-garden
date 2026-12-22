using System.Collections.Concurrent;
using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

public static class HeaderBloom
{
    public static RayStroke[] Circle(Flower flower, int count, double phase, double strength, RayMotion? policy = null)
    {
        var rays = RaySignShape.Of(flower, count);
        if (policy?.Allows(RayRole.Wave) == false) return rays;
        var hero = Array.FindIndex(rays, ray => ray.Hero);
        var r = rays[hero];
        strength = Math.Clamp(strength, 0, 1);
        var turn = Math.IEEERemainder(phase * Math.Tau, Math.Tau) * strength;
        var angle = Math.Atan2(r.X, -r.Y) + turn;
        for (var i = 0; i < rays.Length; i++)
        {
            if (i == hero) continue;
            var a = Math.Atan2(rays[i].X, -rays[i].Y);
            rays[i] = rays[i] with { Half = rays[i].Half + strength * .055 * Math.Pow(.5 + .5 * Math.Cos(a - angle), 4) };
        }
        var radius = Math.Max(Math.Sqrt(r.X * r.X + r.Y * r.Y), rays.Max(ray => Math.Sqrt(ray.X * ray.X + ray.Y * ray.Y)));
        rays[hero] = r with { X = RaySignShape.Mix(r.X, radius * Math.Sin(angle), strength), Y = RaySignShape.Mix(r.Y, -radius * Math.Cos(angle), strength), Angle = r.Angle + turn };
        return rays;
    }

    public static RayStroke[] Wind(Flower flower, int count, double seconds, double strength, RayMotion? policy = null)
    {
        var rays = RaySignShape.Of(flower, count);
        if (policy?.Allows(RayRole.Wave) == false) return rays;
        var phase = Math.Tau * seconds / Timings.Get("lap").Seconds;
        return rays.Select(r => r with { Angle = r.Angle + strength * (.24 + .12 * Math.Sin(phase)) *
            (1 + .28 * Math.Sin(Math.Atan2(r.X, -r.Y) - phase)) }).ToArray();
    }
}

public static class MenuIconMorph
{
    private static readonly ConcurrentDictionary<(Flower, RayIcon, int), RayStroke[]> Shapes = new();

    private static RayStroke[] Shape(Flower flower, RayIcon icon, int count)
    {
        var home = RaySignShape.Of(flower, count);
        var template = MenuIconShape.Strokes(icon);
        var shape = Enumerable.Range(0, count).Select(i => template[(int)((long)i * MenuIconShape.BodyCount / count)]).Append(template[^1]).ToArray();
        // A ring goes around like the outlines of the icons do, ray after ray; a flower of lines does not.
        for (var i = 0; i < shape.Length; i++) shape[i] = shape[i] with { Fill = 0 }; // An icon at rest has the color of the text.
        if (flower.Ring is null) return RayPairs.Order(home, shape);
        var hero = Array.FindIndex(home, r => r.Hero);
        (shape[hero], shape[^1]) = (shape[^1], shape[hero]);
        return shape;
    }

    public static RayStroke[] Frame(Flower flower, RayIcon icon, double progress, RayMotion? policy = null, int count = MenuIconShape.BodyCount)
    {
        var home = RaySignShape.Of(flower, count);
        var shape = Shapes.GetOrAdd((flower, icon, count), key => Shape(key.Item1, key.Item2, key.Item3));
        var hero = Array.FindIndex(home, r => r.Hero);
        var p = MotionEase.At("menu-morph", policy?.Allows(RayRole.Morph) == false ? 1 : progress);
        var frame = home.Select((ray, i) => RaySignShape.Blend(shape[i], ray, p)).ToArray();
        var r = home[hero];
        var a = Math.Atan2(r.X, -r.Y);
        var hop = Math.Sin(Math.PI * p) * .12 / .69;
        frame[hero] = frame[hero] with { X = frame[hero].X + Math.Sin(a) * hop, Y = frame[hero].Y - Math.Cos(a) * hop };
        return frame;
    }
}

public sealed class MenuHoverMotion(Flower flower, RayIcon icon, RayMotion policy)
{
    private bool hovered;
    private double entered;
    private RayStroke[]? previous;
    public void Hover(bool value, double now)
    {
        value &= icon.Blooms;
        if (hovered == value) return;
        previous = Frame(now);
        hovered = value;
        entered = now;
    }
    public bool Moving(double now) => policy.Allows(RayRole.Morph) &&
        (hovered || previous != null && now - entered < Timings.Get("hover").Seconds);
    public RayStroke[] Frame(double now)
    {
        var rest = MenuIconMorph.Frame(flower, icon, 0);
        if (!policy.Allows(RayRole.Morph)) return rest;
        var hover = Timings.Get("hover").Seconds;
        var lap = Timings.Get("lap").Seconds;
        var shake = Timings.Get("shake").Seconds;
        var t = Math.Max(0, now - entered);
        if (!hovered) return previous is null ? rest : SignMorph.Frame(previous, rest, t / hover, policy, "hover");
        var cycle = 2 * hover + lap + shake + Timings.Get("hover-rest").Seconds;
        var first = t < cycle;
        t %= cycle;
        if (t < hover)
        {
            if (!first || previous == null || previous.SequenceEqual(rest))
                return MenuIconMorph.Frame(flower, icon, t / hover, policy);
            return SignMorph.Frame(previous, RaySignShape.Of(flower, MenuIconShape.BodyCount), t / hover, policy, "hover");
        }
        t -= hover;
        if (t < lap)
        {
            var strength = Math.Clamp(Math.Min(t, lap - t) / Timings.Get("lap-fade").Seconds, 0, 1);
            return HeaderBloom.Circle(flower, MenuIconShape.BodyCount, t / lap, strength, policy);
        }
        t -= lap;
        if (t < hover) return MenuIconMorph.Frame(flower, icon, 1 - t / hover, policy);
        var angle = MotionEase.At("shake", (t - hover) / shake) * Math.PI / 180;
        return rest.Select(r => r with { X = r.X * Math.Cos(angle) - r.Y * Math.Sin(angle),
            Y = r.X * Math.Sin(angle) + r.Y * Math.Cos(angle), Angle = r.Angle + angle }).ToArray();
    }
}
