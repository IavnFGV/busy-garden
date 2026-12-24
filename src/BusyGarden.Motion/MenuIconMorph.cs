using System.Collections.Concurrent;
using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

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
        var shape = Still(flower, icon, count);
        // A ring goes around like the outlines of the icons do, ray after ray; a flower of lines does not.
        if (flower.Ring is null) return RayPairs.Order(home, shape);
        var hero = Array.FindIndex(home, r => r.Hero);
        (shape[hero], shape[^1]) = (shape[^1], shape[hero]);
        return shape;
    }

    /// <summary>The icon at rest, its rays in no order of a flower: which becomes which takes time to find, and a window has many icons.
    /// It has the color of the text or its own, and its hero the color of the flower or of the program. Only in an icon with its own color a hero without one is like the rest.</summary>
    public static RayStroke[] Still(Flower flower, RayIcon icon, int? count = null) => MenuIconShape.Strokes(icon, count ?? flower.IconRays)
        .Select(ray => ray with { Fill = ray.Hero && (flower.HeroColor != null || icon.Color == null) ? 1 : 0 }).ToArray();

    /// <param name="count">How many rays; without it as many as the flower wants for its icons.</param>
    public static RayStroke[] Frame(Flower flower, RayIcon icon, double progress, int? count = null)
    {
        var rays = count ?? flower.IconRays;
        var home = RaySignShape.Of(flower, rays);
        var shape = Shapes.GetOrAdd((flower, icon, rays), key => Shape(key.Item1, key.Item2, key.Item3));
        var life = FlowerLife.Of(flower);
        var p = life.Ease(Math.Clamp(progress, 0, 1));
        return p <= 0 ? [.. shape] : p >= 1 ? home : life.Turn(flower, shape, home, p);
    }
}

/// <summary>An icon under the mouse goes round by the table IH: the flower, the icon again, a shake, a rest, and from the start.</summary>
public sealed class MenuHoverMotion(Flower flower, RayIcon icon, RayMotion policy)
{
    private readonly HeroMotion hero = new(MotionHeroes.Get("IH"), "дома", policy);
    private readonly FlowerLife life = FlowerLife.Of(flower);
    private bool hovered, visited;
    private RayStroke[] left = []; // What was seen when the mouse came or went.

    public void Hover(bool value, double now)
    {
        value &= icon.Blooms;
        if (hovered == value) return;
        visited = true;
        left = Frame(now);
        hovered = value;
        hero.Dispatch("U", value ? "sign.on" : "sign.off", now);
    }

    public bool Moving(double now)
    {
        if (!policy.Allows(RayRole.Morph)) return false;
        hero.Advance(now);
        return hero.State != "дома";
    }

    public RayStroke[] Frame(double now)
    {
        if (!visited) return MenuIconMorph.Still(flower, icon);
        var rest = MenuIconMorph.Frame(flower, icon, 0);
        if (!policy.Allows(RayRole.Morph)) return rest;
        hero.Advance(now);
        var p = hero.Progress(now);
        var home = RaySignShape.Of(flower, flower.IconRays);
        switch (hero.State)
        {
            case "превращается":
                return hero.TransitionId == "IH-9" ? SignMorph.Frame(left, home, p, policy, "hover") : MenuIconMorph.Frame(flower, icon, p);
            case "в цветке":
                return policy.Allows(RayRole.Wave) ? life.InIcon(flower, flower.IconRays, now - hero.Entered) : home;
            case "возвращается":
                return MenuIconMorph.Frame(flower, icon, 1 - p);
            case "встряхивается":
                var angle = MotionEase.At("shake", p) * Math.PI / 180;
                return rest.Select(r => r with { X = r.X * Math.Cos(angle) - r.Y * Math.Sin(angle),
                    Y = r.X * Math.Sin(angle) + r.Y * Math.Cos(angle), Angle = r.Angle + angle }).ToArray();
            case "распадается":
                return SignMorph.Frame(left, rest, p, policy, "hover");
            default:
                return rest;
        }
    }
}
