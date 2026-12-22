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
        if (flower.Ring is null) return RayPairs.Order(FlowerLife.Of(flower).Gathers(flower, count), shape);
        var hero = Array.FindIndex(home, r => r.Hero);
        (shape[hero], shape[^1]) = (shape[^1], shape[hero]);
        return shape;
    }

    public static RayStroke[] Frame(Flower flower, RayIcon icon, double progress, RayMotion? policy = null, int count = MenuIconShape.BodyCount)
    {
        var home = RaySignShape.Of(flower, count);
        var shape = Shapes.GetOrAdd((flower, icon, count), key => Shape(key.Item1, key.Item2, key.Item3));
        var life = FlowerLife.Of(flower);
        var p = life.Ease(policy?.Allows(RayRole.Morph) == false ? 1 : Math.Clamp(progress, 0, 1));
        return p <= 0 ? [.. shape] : p >= 1 ? home : life.Turn(flower, shape, home, p);
    }
}

public sealed class MenuHoverMotion(Flower flower, RayIcon icon, RayMotion policy)
{
    private bool hovered;
    private double entered;
    private RayStroke[]? previous;
    private double turned; // How far the icon was on its way when the mouse came or went.
    private readonly FlowerLife life = FlowerLife.Of(flower);
    public void Hover(bool value, double now)
    {
        value &= icon.Blooms;
        if (hovered == value) return;
        previous = Frame(now);
        turned = Turned(now);
        // Nothing to fade if the drawing is just on its way.
        if (life.SameWayBack && previous.SequenceEqual(MenuIconMorph.Frame(flower, icon, turned, policy))) previous = null;
        hovered = value;
        entered = now;
    }

    // The way there and back is one way, the mouse only changes the direction.
    private double Turned(double now) => hovered ? Math.Min(1, turned + Math.Max(0, now - entered) / life.TurnSeconds)
        : Math.Max(0, turned - Math.Max(0, now - entered) / Timings.Get("hover").Seconds);

    private RayStroke[] SameWay(double now)
    {
        var frame = MenuIconMorph.Frame(flower, icon, Turned(now), policy);
        var t = Math.Max(0, now - entered);
        if (hovered)
        {
            var lived = t - (1 - turned) * life.TurnSeconds;
            if (lived > 0 && lived < life.IconSeconds && policy.Allows(RayRole.Wave)) frame = life.InIcon(flower, MenuIconShape.BodyCount, lived);
        }
        // It was turned back in the middle of its life or of another fade: that fades on the way.
        var fade = RaySignShape.Smooth(2 * t / Timings.Get("hover").Seconds);
        return previous == null || fade >= 1 ? frame : frame.Select((ray, i) => RaySignShape.Blend(previous[i], ray, fade)).ToArray();
    }

    public bool Moving(double now) => policy.Allows(RayRole.Morph) && (life.SameWayBack
        ? hovered ? now - entered < (1 - turned) * life.TurnSeconds + life.IconSeconds : Turned(now) > 0
        : hovered ? life.Repeats || now - entered < Timings.Get("hover").Seconds + life.IconSeconds
            : previous != null && now - entered < Timings.Get("hover").Seconds);

    public RayStroke[] Frame(double now)
    {
        var rest = MenuIconMorph.Frame(flower, icon, 0);
        if (!policy.Allows(RayRole.Morph)) return rest;
        if (life.SameWayBack) return SameWay(now);
        var hover = Timings.Get("hover").Seconds;
        var living = life.IconSeconds;
        var shake = Timings.Get("shake").Seconds;
        var t = Math.Max(0, now - entered);
        if (!hovered) return previous is null ? rest : SignMorph.Frame(previous, rest, t / hover, policy, "hover");
        var cycle = 2 * hover + living + shake + Timings.Get("hover-rest").Seconds;
        var first = t < cycle;
        if (life.Repeats) t %= cycle;
        if (t < hover)
        {
            if (!first || previous == null || previous.SequenceEqual(rest))
                return MenuIconMorph.Frame(flower, icon, t / hover, policy);
            return SignMorph.Frame(previous, RaySignShape.Of(flower, MenuIconShape.BodyCount), t / hover, policy, "hover");
        }
        t -= hover;
        if (t < living && policy.Allows(RayRole.Wave)) return life.InIcon(flower, MenuIconShape.BodyCount, t);
        if (t < living || !life.Repeats) return RaySignShape.Of(flower, MenuIconShape.BodyCount);
        t -= living;
        if (t < hover) return MenuIconMorph.Frame(flower, icon, 1 - t / hover, policy);
        var angle = MotionEase.At("shake", (t - hover) / shake) * Math.PI / 180;
        return rest.Select(r => r with { X = r.X * Math.Cos(angle) - r.Y * Math.Sin(angle),
            Y = r.X * Math.Sin(angle) + r.Y * Math.Cos(angle), Angle = r.Angle + angle }).ToArray();
    }
}
