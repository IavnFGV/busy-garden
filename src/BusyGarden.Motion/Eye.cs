using System.Collections.Concurrent;
using BusyGarden.Motion.Data;
using Point = (double X, double Y);

namespace BusyGarden.Motion;

/// <summary>How the eye stands.</summary>
/// <param name="Open">The lid: 1 is the eye at rest, 0 closed.</param>
/// <param name="X">Where it looks, from -1 to 1; Y goes down.</param>
public readonly record struct EyePose(double Open, double X = 0, double Y = 0)
{
    public static EyePose Calm { get; } = new(1);
    public static EyePose Mix(EyePose a, EyePose b, double p) => new(RaySignShape.Mix(a.Open, b.Open, p), RaySignShape.Mix(a.X, b.X, p), RaySignShape.Mix(a.Y, b.Y, p));
}

/// <summary>A line with round ends and corners.</summary>
public sealed record EyeLine(Point[] Points, double Width);
public readonly record struct EyeDisc(double X, double Y, double Radius);

/// <summary>The yellow: a disc with a hole, or a line on its way to a disc.</summary>
public sealed record EyeGold(EyeDisc Spot, EyeDisc Hole, EyeLine? Line = null);

/// <summary>One frame in the units of the flower, y goes down. Drawn in this order: the lines, the yellow and the pupil inside the veil, the lid.</summary>
public sealed record EyePicture
{
    /// <summary>Half of the side of its square.</summary>
    public required double Reach { get; init; }

    /// <summary>The lines and the lid: 0 has the color of the text, 1 the colors of the flower from -1 to 1. The yellow is always yellow.</summary>
    public required double Share { get; init; }
    public required IReadOnlyList<EyeLine> Lines { get; init; }
    public required EyeGold Gold { get; init; }
    public required EyeDisc Pupil { get; init; }

    /// <summary>The pupil: 0 has the color of the text, 1 its own.</summary>
    public required double Dark { get; init; }
    public required EyeLine Lid { get; init; }

    /// <summary>The eye is seen only inside of this closed outline: its top is the lid.</summary>
    public required Point[] Veil { get; init; }
}

/// <summary>
/// Draws a flower with two heroes, the eye and the lid: from straight ahead, its petals are one line. rays.js does the same for pages.
/// The author has approved it on 24 December 2026 in the mockup of Busy Eyebright.
/// </summary>
public sealed class Eye
{
    /// <summary>Pieces of the lid, and of any bent line.</summary>
    internal const int Steps = 16;
    private const int Pieces = 13; // Of one line of the edge.
    private static readonly ConcurrentDictionary<Flower, Eye> Known = new(ReferenceEqualityComparer.Instance);

    private readonly Flower flower;
    private readonly FlowerEye spec;
    private readonly EyeSize middle;
    private readonly (Point A, Point B)[] rim;
    private readonly ConcurrentDictionary<RayIcon, Parts> icons = new();

    internal readonly record struct Look(EyeDisc Spot, EyeDisc Pupil, Point[] Lid);
    private sealed record Parts((Point A, Point B)[] Body, bool Hidden, ((Point A, Point B) From, Point To)[] Dashes, EyeDisc? Ring, RayStroke Hero, Point[] Lid, double Width, bool Thick);

    private Eye(Flower flower)
    {
        (this.flower, spec) = (flower, flower.Eye!);
        middle = spec.Sizes.Single(size => size.Drawing == EyeDrawing.Rim);
        var own = flower.Lines!.Where(line => !line.Hero).Select(line => line.Points.Select(p => To(p, flower.Box!)).ToArray()).ToArray();
        rim = [.. own.Concat(own.Reverse().Select(line => line.Reverse().Select(p => (-p.X, p.Y)).ToArray())).SelectMany(line => Chop(line, Pieces))];
    }

    /// <summary>Null for a flower with one hero.</summary>
    public static Eye? Of(Flower? flower) => flower?.Eye is null ? null : Known.GetOrAdd(flower, own => new(own));

    /// <summary>The lid of a quiet program.</summary>
    public EyePose Drowsy => new(spec.Drowsy);

    /// <summary>The author has given the heroes their places in this icon. In any other the eye is its hero and the lid its longest straight line.</summary>
    public bool Knows(RayIcon icon) => spec.Icons.ContainsKey(icon.Id);

    // ---- The flower

    /// <param name="size">The side of the square it is drawn in, in units of the window: a small one has fewer and thicker lines.</param>
    public EyePicture Draw(EyePose pose, double size)
    {
        var at = At(size);
        var (look, width) = (See(at, pose), at.Width / flower.Box!.Radius);
        if (at.Drawing == EyeDrawing.Rim) width = Math.Max(width, Pen(at, size));
        return new()
        {
            Reach = at.Reach, Share = 1, Dark = 1, Pupil = look.Pupil, Gold = new(look.Spot, look.Pupil with { Radius = 0 }), Lid = new(look.Lid, width), Veil = Veil(look.Lid, 0),
            Lines = at.Drawing switch
            {
                EyeDrawing.Rim => [.. Chains(rim).Select(points => new EyeLine(points, width))],
                EyeDrawing.Veins => [.. flower.Rays(flower.Steps![^1].Rays).Where(ray => !ray.Hero && ray.Part != RayPart.Stem).Select(ray => new EyeLine(Along(ray), ray.Width))],
                _ => Small(size),
            },
        };
    }

    /// <summary>The way from the flower an icon has opened into, at 0, to the one of this size, at 1.</summary>
    public EyePicture Land(EyePose pose, double progress, double size)
    {
        var (to, look, p) = (Draw(pose, size), See(middle, pose), Math.Clamp(progress, 0, 1));
        var scale = to.Reach / middle.Reach;
        EyeDisc Own(EyeDisc disc) => new(disc.X * scale, disc.Y * scale, disc.Radius * scale);
        var lid = look.Lid.Zip(to.Lid.Points, (a, b) => Mix((a.X * scale, a.Y * scale), b, p)).ToArray();
        var thin = Math.Max(middle.Width / flower.Box!.Radius, Pen(middle, size)) * scale;
        return to with
        {
            // The veins come at once: the edge of the petals has no place for them on the way.
            Lines = [.. to.Lines.Select(line => line with { Width = At(size).Drawing == EyeDrawing.Veins ? line.Width : Mix(thin, line.Width, p) })],
            Gold = to.Gold with { Spot = Mix(Own(look.Spot), to.Gold.Spot, p) }, Pupil = Mix(Own(look.Pupil), to.Pupil, p), Lid = new(lid, Mix(thin, to.Lid.Width, p)), Veil = Veil(lid, 0),
        };
    }

    private EyeSize At(double size) => spec.Sizes.FirstOrDefault(own => size <= own.UpTo) ?? spec.Sizes[^1];

    internal Look Rest(EyePose pose) => See(middle, pose);

    private EyeLine[] Small(double size)
    {
        var icon = flower.Icons.FirstOrDefault(own => size <= own.UpTo) ?? flower.Icons[^1];
        return [.. Unfold(icon.Lines.Where(line => !line.Hero), icon.Box).Select(line => new EyeLine(Sampled(line, Steps), icon.Width / icon.Box.Radius))];
    }

    // Open and closed are the same in every size, only the dozing lid between them is lower.
    private double Open(EyeSize at, double open) => at.Drowsy is not { } low ? open :
        open <= spec.Drowsy ? open * low / spec.Drowsy : low + (open - spec.Drowsy) * (1 - low) / (1 - spec.Drowsy);

    private Look See(EyeSize at, EyePose pose)
    {
        var (k, open) = (1 / flower.Box!.Radius, Open(at, pose.Open));
        // Halfway down the ends of the lid sink a little, or it would become a straight line and look sullen.
        var (peak, edge, more) = (Mix(at.Spot + 1, 3 - at.Top, open), 36 * open * (1 - open), at.Spot - at.Pupil - 3);
        return new(new(pose.X * 3 * k, (at.Y + pose.Y * 3) * k, at.Spot * k), new(pose.X * (3 + more) * k, (at.Y + pose.Y * (3 + more * .8)) * k, at.Pupil * k),
            Sampled([(-at.Half * k, (at.Y + edge) * k), (0, (at.Y + 2 * peak - edge) * k), (at.Half * k, (at.Y + edge) * k)], Steps));
    }

    // On the way to an icon the edge goes up and lets the eye out.
    private static Point[] Veil(Point[] lid, double up) => [(-3, lid[0].Y - up), .. lid.Select(p => (p.X, p.Y - up)), (3, lid[^1].Y - up), (3, 3), (-3, 3)];

    private double Pen(EyeSize at, double size) => spec.Pen * at.Reach * 2 / Math.Max(1, size);

    // ---- An icon

    /// <summary>From the icon at 0 to the flower at 1, already through an ease. Both heroes go all the way.</summary>
    public EyePicture Icon(RayIcon icon, double progress, EyePose pose, double size)
    {
        var (own, look, p) = (icons.GetOrAdd(icon, Read), See(middle, pose), Math.Clamp(progress, 0, 1));
        var least = Pen(middle, size);
        var thin = Math.Max(own.Width, least);
        var width = Mix(thin, Math.Max(middle.Width / flower.Box!.Radius, least), p);
        var gold = own.Thick ? Math.Max(own.Hero.Width, least) : thin * spec.HeroScale;
        var body = own.Hidden && p <= 0 ? [] : Chains(own.Body.Select((piece, i) => (Mix(piece.A, rim[i].A, p), Mix(piece.B, rim[i].B, p)))).Select(points => new EyeLine(points, width));
        var dashes = p >= .8 ? [] : own.Dashes.Select(dash => new EyeLine([Mix(dash.From.A, dash.To, p / .8), Mix(dash.From.B, dash.To, p / .8)], thin));

        EyeGold yellow;
        EyeDisc pupil;
        var dark = 1.0;
        if (own.Ring is { } ring)
        {
            var hole = Mix(ring with { Radius = Math.Max(0, ring.Radius - gold / 2) }, look.Pupil, p);
            yellow = new(Mix(ring with { Radius = ring.Radius + gold / 2 }, look.Spot, p), hole);
            pupil = hole with { Radius = Math.Min(hole.Radius, look.Pupil.Radius * Math.Min(1, p / .6) + (p > .6 ? hole.Radius * (p - .6) : 0)) };
            dark = Math.Clamp(p * 2 - .8, 0, 1);
        }
        else
        {
            var ray = RaySignShape.Blend(own.Hero with { Width = gold }, new(look.Spot.X, look.Spot.Y, own.Hero.Angle, .0005, look.Spot.Radius * 2, Hero: true), p);
            var seen = Math.Max(0, (p - .4) / .6);
            yellow = new(look.Spot, look.Pupil with { Radius = 0 }, new([On(ray.Ray, -ray.Half, 0), On(ray.Ray, ray.Along, ray.Across), On(ray.Ray, ray.Half, 0)], ray.Width));
            pupil = new(Mix(ray.X, look.Pupil.X, seen), Mix(ray.Y, look.Pupil.Y, seen), Math.Min(ray.Width / 2, look.Pupil.Radius) * seen);
        }
        return new()
        {
            Reach = middle.Reach, Share = p, Dark = dark, Lines = [.. body, .. dashes], Gold = yellow, Pupil = pupil,
            Lid = new([.. own.Lid.Select((point, i) => Mix(point, look.Lid[i], p))], width), Veil = Veil(look.Lid, 4 * (1 - p)),
        };
    }

    private Parts Read(RayIcon icon)
    {
        var box = icon.Box ?? Icons.Common.Box;
        Point[] Line(double[][] points) => [.. points.Select(p => To(p, box))];
        var (hero, all) = (icon.Lines!.Single(line => line.Hero), Unfold(icon.Lines!.Where(line => !line.Hero), box));
        var own = spec.Icons.GetValueOrDefault(icon.Id);
        var straight = all.Where(line => line.Length == 2).ToArray();
        Point[][] chain = own != null ? [.. own.Lid.Select(Line)] : [(straight.Length > 0 ? straight : all).Aggregate((a, b) => Long(b) > Long(a) + 1e-9 ? b : a)];
        var lid = Enumerable.Range(0, Steps + 1).Select(i =>
        {
            var t = (double)i / Steps * chain.Length;
            var k = Math.Min(chain.Length - 1, (int)t);
            return At(chain[k], t - k);
        }).ToArray();
        EyeDisc? ring = own?.Ring is { } r && To(r, box) is var c ? new(c.X, c.Y, r[2] / box.Radius) : null;

        var left = own?.Lines is { } lines ? lines.Select(Line).ToArray() : (ring == null ? all : [.. all, Line(hero.Points)]).Where(line => !Taken(line)).ToArray();
        var hidden = left.Length == 0;
        if (hidden)
        {
            var (from, to) = (To(hero.Points[0], box), To(hero.Points[^1], box));
            var round = ring ?? new((from.X + to.X) / 2, (from.Y + to.Y) / 2, .02 / box.Radius);
            Point Around(int i) => (round.X + round.Radius * Math.Cos(Math.Tau * i / Steps), round.Y + round.Radius * Math.Sin(Math.Tau * i / Steps));
            left = [.. Enumerable.Range(0, Steps).Select(i => new[] { Around(i), Around(i + 1) })];
        }
        var dashes = (own?.Dashes ?? []).Select(Line).Select(dash => ((dash[0], dash[^1]), rim.Select(piece => piece.A).Aggregate((a, b) => Far(b, dash[0]) < Far(a, dash[0]) - 1e-9 ? b : a))).ToArray();
        var thick = icon.Lines!.FirstOrDefault(line => !line.Hero && line.Width != null)?.Width;
        return new(Spin(left), hidden, dashes, ring, new RayStroke(icon.Strokes(rim.Length)[^1]), lid, thick is { } pen ? pen / box.Radius : Icons.Common.Width / Icons.Common.Box.Radius, thick != null);

        // The lid and the ring are the heroes, the petals do not take them.
        bool Taken(Point[] line)
        {
            var (points, near) = (Sampled(line, 4), .01 / box.Radius);
            return points.All(p => lid.Zip(lid.Skip(1)).Any(piece => Beside(p, piece.First, piece.Second) < near))
                || ring is { } eye && points.All(p => Far(p, (eye.X, eye.Y)) < eye.Radius + near);
        }
    }

    // The lines as one thread of as many pieces as the edge has. It starts and goes round so that its way to the petals is the shortest.
    private (Point A, Point B)[] Spin(Point[][] lines)
    {
        var (total, done, given, n) = (lines.Sum(Long), 0.0, 0, rim.Length);
        var thread = new List<(Point A, Point B)>();
        foreach (var line in lines)
        {
            done += Long(line);
            var upTo = (int)Math.Floor(done / total * n + .5);
            if (upTo > given) thread.AddRange(Chop(line, upTo - given));
            given = upTo;
        }
        var (best, answer) = (double.PositiveInfinity, rim);
        foreach (var way in new[] { [.. thread], Enumerable.Reverse(thread).Select(piece => (A: piece.B, B: piece.A)).ToArray() })
            for (var shift = 0; shift < n; shift++)
            {
                var sum = 0.0;
                for (var i = 0; i < n; i += 2)
                {
                    var (a, b) = (way[(i + shift) % n].A, rim[i].A);
                    sum += (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
                }
                if (sum < best - 1e-9) (best, answer) = (sum, [.. Enumerable.Range(0, n).Select(i => way[(i + shift) % n])]);
            }
        return answer;
    }

    // ---- Points

    private static double Mix(double a, double b, double p) => RaySignShape.Mix(a, b, p);
    private static Point Mix(Point a, Point b, double p) => (Mix(a.X, b.X, p), Mix(a.Y, b.Y, p));
    private static EyeDisc Mix(EyeDisc a, EyeDisc b, double p) => new(Mix(a.X, b.X, p), Mix(a.Y, b.Y, p), Mix(a.Radius, b.Radius, p));
    private static double Far(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    private static double Long(Point[] line) => Far(line[0], line[^1]);
    private static Point To(double[] p, RayBox box) => ((p[0] - box.Center[0]) / box.Radius, (p[1] - box.Center[1]) / box.Radius);

    private static Point[][] Unfold(IEnumerable<RayLine> lines, RayBox box) =>
        [.. lines.Select(line => (line.Mirror, Points: line.Points.Select(p => To(p, box)).ToArray())).SelectMany(line => line.Mirror ? [line.Points, line.Points.Select(p => (-p.X, p.Y)).ToArray()] : new[] { line.Points })];

    private static Point At(Point[] p, double t)
    {
        if (p.Length == 2) return Mix(p[0], p[1], t);
        double Quad(double a, double c, double b) => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;
        return (Quad(p[0].X, p[1].X, p[2].X), Quad(p[0].Y, p[1].Y, p[2].Y));
    }

    private static Point[] Sampled(Point[] line, int count) => [.. Enumerable.Range(0, count + 1).Select(i => At(line, (double)i / count))];
    private static IEnumerable<(Point A, Point B)> Chop(Point[] line, int count) => Sampled(line, count) is var points ? points.Zip(points.Skip(1)) : [];

    private static double Beside(Point p, Point a, Point b)
    {
        var far = Far(a, b);
        var t = far > 0 ? Math.Clamp(((p.X - a.X) * (b.X - a.X) + (p.Y - a.Y) * (b.Y - a.Y)) / (far * far), 0, 1) : 0;
        return Far(p, Mix(a, b, t));
    }

    // Pieces that touch are one line.
    private static List<Point[]> Chains(IEnumerable<(Point A, Point B)> pieces)
    {
        var all = new List<List<Point>>();
        foreach (var (a, b) in pieces)
        {
            if (all.Count == 0 || Far(a, all[^1][^1]) > .002) all.Add([a]);
            all[^1].Add(b);
        }
        return [.. all.Select(line => line.ToArray())];
    }

    private static Point On(DataRay ray, double along, double across) =>
        (ray.X + Math.Cos(ray.Angle) * along - Math.Sin(ray.Angle) * across, ray.Y + Math.Sin(ray.Angle) * along + Math.Cos(ray.Angle) * across);

    private static Point[] Along(DataRay ray) => [On(ray, -ray.Half, 0), On(ray, 0, ray.Bend), On(ray, ray.Half, 0)];
}
