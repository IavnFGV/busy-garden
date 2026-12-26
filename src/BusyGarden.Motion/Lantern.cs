using System.Collections.Concurrent;
using BusyGarden.Motion.Data;
using Point = (double X, double Y);

namespace BusyGarden.Motion;

/// <summary>What the lantern does under the mouse.</summary>
public enum LanternTurn { None, Sway, Glow, Peek }

/// <summary>How the lantern stands.</summary>
/// <param name="Open">The husk: 0 closed, 1 wide open at the bottom.</param>
/// <param name="Berry">0 on the stem, 1 on the ground.</param>
/// <param name="Light">Of the berry, of the lines near it and of the glow.</param>
public readonly record struct LanternPose(double Open, double Berry, double Light)
{
    /// <summary>The berry aside and above its place.</summary>
    public double Aside { get; init; }
    public double Hop { get; init; }

    /// <summary>The whole lantern moved.</summary>
    public double X { get; init; }
    public double Y { get; init; }

    /// <summary>Ribs the husk has turned by. A whole one looks like none.</summary>
    public double Spin { get; init; }

    public LanternTurn Turn { get; init; }
    public double Seconds { get; init; }
    public double Strength { get; init; }

    public static LanternPose Lit { get; } = new(0, 0, 1);
    public static LanternPose Out { get; } = new(.55, 1, 0);

    public static LanternPose Mix(LanternPose a, LanternPose b, double p) =>
        new(RaySignShape.Mix(a.Open, b.Open, p), RaySignShape.Mix(a.Berry, b.Berry, p), RaySignShape.Mix(a.Light, b.Light, p))
        {
            Aside = RaySignShape.Mix(a.Aside, b.Aside, p), Hop = RaySignShape.Mix(a.Hop, b.Hop, p), X = RaySignShape.Mix(a.X, b.X, p), Y = RaySignShape.Mix(a.Y, b.Y, p),
        };
}

/// <summary>The two drawings of a download.</summary>
public enum LanternDownload
{
    /// <summary>A ring that turns gold clockwise and an arrow that drips on it.</summary>
    Ring,

    /// <summary>The whole husk is an arrow, the stem drips into it.</summary>
    Arrow,
}

/// <param name="Load">0 the lantern, 1 the drawing of the download.</param>
/// <param name="Share">How much is downloaded. There is exactly as much gold, or color in the other flowers.</param>
/// <param name="Drop">The way of one drop, from 0 to 1; null when nothing drips.</param>
/// <param name="Swap">From the drawing Was to the drawing Kind.</param>
public readonly record struct LanternLoading(double Load, double Light, double Share, LanternDownload Kind, double? Drop = null, LanternDownload Was = LanternDownload.Ring, double Swap = 1)
{
    /// <summary>Seconds since the download has begun, for a flower with a pace of its own; null when nothing moves.</summary>
    public double? Time { get; init; }
}

/// <param name="Lit">For every Step of the points: how much of the color of the hero it takes.</param>
/// <param name="Widths">For every Step, or one for all.</param>
public sealed record LanternLine(Point[] Points, double[] Lit, double[] Widths, double Soft, int Step);

/// <summary>Lines of the color of the hero: the berry itself is a very short one.</summary>
public sealed record LanternGold(IReadOnlyList<Point[]> Paths, double Width, double Glint);

/// <summary>One frame, in the units of the flower: the husk is about 1 from the middle, y goes down. Drawn in this order.</summary>
public sealed record LanternPicture
{
    public required Point Heart { get; init; }

    /// <summary>Less than 1 where the light is seen for long and must not tire the eye.</summary>
    public double Calm { get; init; } = 1;
    public required IReadOnlyList<LanternLine> Lines { get; init; }

    /// <summary>The filling of the arrow.</summary>
    public Point[]? Juice { get; init; }
    public required LanternGold Gold { get; init; }
    public (Point At, double Radius, bool Shines)? Drop { get; init; }
}

/// <summary>
/// Draws a flower that is a surface: ten ribs around, six of them seen, the sides between them sink in like paper on a frame.
/// Only lines, as in every flower: a dark side has more of them. At the bottom it parts along the folds.
/// The author has approved it on 24 December 2026 in the mockup of Busy Physalis.
/// </summary>
public sealed class Lantern
{
    /// <summary>Points of a line that turns into another one, less one. Three make a piece of one color.</summary>
    internal const int Steps = 36;
    private const int Piece = 3;
    private const double Rib = Math.PI / 5, Ring = .98, Middle = .06;

    private static readonly ConcurrentDictionary<string, Lantern> Known = new();
    private static readonly double[] Ribs = [-2.5, -1.5, -.5, .5, 1.5, 2.5];

    // A rib and the fold beside it. The two sides of one fold are apart by a hair: there the husk parts.
    private static readonly (double Rib, double Fold)[] Halves = [.. Ribs.SelectMany(k => new[] { (Rib: k, Fold: k - .5), (Rib: k, Fold: k + .5) })
        .Where(half => Math.Abs(half.Fold) < 2.6).Select(half => (half.Rib * Rib, (half.Fold - Math.Sign(half.Fold - half.Rib) * .002) * Rib))];
    private static readonly (double, double)[] More = [(-3.5 * Rib, -3.002 * Rib), (-2.5 * Rib, -2.998 * Rib)]; // Comes in sight when it turns.
    private static readonly Point[] Arrow = [(0, -.52), (.14, -.52), (.14, .02), (.44, .02), (0, .56)];
    private static readonly Point[] HalfArrow = Even(Straight(Arrow)), OpenArrow = Even(Straight(Arrow[1..]));

    private readonly FlowerLantern spec;
    private readonly Way[] ways;
    private readonly ConcurrentDictionary<string, Outline> outlines = new();

    private sealed record Way(double Turn, Func<double, LanternPose, Point> At, bool IsRib = false, bool IsStem = false, double Soft = 1);
    private sealed record Outline(Point[][] Lines, Point[][] Gold, double Thin, double GoldWidth, bool Glint);

    private Lantern(FlowerLantern spec)
    {
        this.spec = spec;
        ways = [.. Ribs.Select(k => new Way(k, (v, pose) => Husk(k * Rib, v, pose), IsRib: true)),
            .. Halves.Select(half => new Way(half.Fold / Rib, (v, pose) => Husk(half.Fold, v, pose), Soft: .75)),
            new Way(0, Stem, IsStem: true)];
    }

    /// <summary>Null for a flower of rays.</summary>
    public static Lantern? Of(Flower? flower) => flower?.Lantern is { } spec ? Known.GetOrAdd(flower.Id, _ => new(spec)) : null;

    /// <summary>It knows how this icon becomes the lantern. Another one turns ray by ray, like in any flower.</summary>
    public bool Knows(RayIcon icon) => spec.Icons.ContainsKey(icon.Id);

    private static double Mix(double a, double b, double p) => a + (b - a) * p;
    private static Point Mix(Point a, Point b, double p) => (Mix(a.X, b.X, p), Mix(a.Y, b.Y, p));
    private static double Clamp(double v) => Math.Clamp(v, 0, 1);
    private static double Smooth(double v) => RaySignShape.Smooth(v);
    private static double Far(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    private static double Quad(double a, double c, double b, double t) => (1 - t) * (1 - t) * a + 2 * t * (1 - t) * c + t * t * b;
    private static double Lap(double seconds) => Math.Tau * seconds / Timings.Get("lap").Seconds;

    // ---- The surface

    private double Side(double v, int k)
    {
        var (side, n) = (spec.Side, spec.Side.Length - 1);
        var x = Clamp(v) * n;
        var i = Math.Min(n - 1, (int)x);
        var t = x - i;
        double At(int j) => j < 0 ? 2 * side[0][k] - side[1][k] : j > n ? 2 * side[n][k] - side[n - 1][k] : side[j][k];
        var (a, b, c, d) = (At(i - 1), At(i), At(i + 1), At(i + 2));
        return .5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
    }

    // Between two ribs the side sinks in: 1 on a rib, less in the fold.
    private static double Sink(double turn)
    {
        var u = turn / Rib - .5;
        return 1 - .15 * Math.Sin(Math.Abs(u - Math.Round(u)) * Math.PI);
    }

    // The husk, the stem and the berry hang on the end of the stem and sway together.
    private Point Sway(Point p, LanternPose pose)
    {
        if (pose.Turn != LanternTurn.Sway) return p;
        var top = spec.Stem[^1][1];
        var angle = .18 * pose.Strength * Math.Sin(Lap(pose.Seconds)) * Clamp((p.Y - top) / .5);
        return (p.X * Math.Cos(angle) - (p.Y - top) * Math.Sin(angle), p.X * Math.Sin(angle) + (p.Y - top) * Math.Cos(angle) + top);
    }

    private static double Turned(double turn, double spin) => Math.Clamp(turn / Rib + spin, -2.5, 2.5) * Rib;

    private Point Husk(double turn, double v, LanternPose pose)
    {
        if (pose.Spin != 0) turn = Turned(turn, pose.Spin);
        var low = Math.Max(0, (v - .5) * 2);
        var sink = Sink(turn);
        var (radius, y) = (Side(v, 0) * sink, Side(v, 1));
        // Four leaves: which one this line is on and how far from its middle.
        var leaf = Math.Abs(turn) > 1.257 ? Math.Sign(turn) * 1.885 : (turn < 0 ? -1 : 1) * .628;
        var (off, open) = (turn - leaf, pose.Open * Smooth(low * 1.1));
        var wide = .78 * (1 - low) * (1 + .35 * low) * sink;
        return Sway((Mix(radius * Math.Sin(turn), (.78 + (Math.Abs(leaf) > 1 ? .2 : .62) * low * low) * Math.Sin(leaf) * Mix(Math.Cos(off), 1, low) + wide * Math.Cos(leaf) * Math.Sin(off), open),
            Mix(y, -.2 + 1.26 * low - .42 * low * low, open) + Math.Cos(turn) * radius * .28 * (1 - open * .6)), pose);
    }

    private Point Stem(double t, LanternPose pose)
    {
        var p = spec.Stem;
        return Sway((Quad(p[0][0], p[1][0], p[2][0], t), Quad(p[0][1], p[1][1], p[2][1], t)), pose);
    }

    private static double Peek(LanternPose pose) => pose.Turn == LanternTurn.Peek ? pose.Strength * (.5 - .5 * Math.Cos(Lap(pose.Seconds))) : 0;

    private Point Berry(LanternPose pose)
    {
        var down = pose.Berry + .42 * Peek(pose) * (1 - pose.Berry);
        var at = Sway((0, Mix(spec.Berry, spec.Ground, down)), pose);
        return (at.X + pose.Aside, at.Y - pose.Hop);
    }

    // The light of the berry on a line this far from it.
    private static double Shine(double far, LanternPose pose) => Clamp(pose.Light * .85 * Math.Exp(-far * far * 2.2)
        + (pose.Turn == LanternTurn.Glow ? pose.Strength * Clamp(Math.Sin(Lap(pose.Seconds) * 1.5 - far * 4)) * .8 : 0));

    // ---- The lantern

    /// <param name="size">The side of the square it is drawn in, in units of the window: a small one has fewer and thicker lines.</param>
    public LanternPicture Draw(LanternPose pose, double size)
    {
        if (Peek(pose) is > 0 and var peek) pose = pose with { Open = Math.Max(pose.Open, .8 * peek) };
        var (berry, pen) = (Berry(pose), Pen(size));
        var heart = Heart(pose);
        var lines = new List<LanternLine>();
        if (size <= 28)
        {
            var n = size <= 20 ? 2 : 4;
            for (var i = 0; i < n; i++)
            {
                var part = n == 2 ? 2 * i - 1 : (-1 + (2 * i + 1.0) / n) / (1 - 1.0 / n);
                var turn = Mix(Math.Asin(part), part * Math.PI / 2, .5) * .995;
                Add(v => Husk(turn, v, pose), 6, _ => pen);
            }
        }
        else
        {
            lines.AddRange(Shades(pose, size));
            foreach (var (_, fold) in pose.Spin != 0 ? [.. More, .. Halves] : Halves) Add(v => Husk(fold, v, pose), 8, _ => pen * .5);
            foreach (var k in pose.Spin != 0 ? [-3.5, .. Ribs] : Ribs) Add(v => Husk(k * Rib, v, pose), 8, v => pen * (1.3 - .6 * v));
        }
        Add(t => Stem(t, pose), 2, _ => pen * 1.5);
        return new()
        {
            Heart = berry, Lines = lines,
            Gold = new([Dot(berry)], size <= 20 ? .54 : size <= 48 ? .5 : .46, size > 28 ? 1 : 0),
        };

        void Add(Func<double, Point> at, int pieces, Func<double, double> width) => lines.Add(Cut(at, pieces, width, heart, pose));
    }

    private static LanternLine Cut(Func<double, Point> at, int pieces, Func<double, double> width, Point heart, LanternPose pose, double soft = 1)
    {
        var points = new Point[pieces * Piece + 1];
        for (var i = 0; i < points.Length; i++) points[i] = at((double)i / (points.Length - 1));
        var (lit, widths) = (new double[pieces], new double[pieces]);
        for (var i = 0; i < pieces; i++) (lit[i], widths[i]) = (Shine(Far(at((i + .5) / pieces), heart), pose), width((i + .5) / pieces));
        return new(points, lit, widths, soft, Piece);
    }

    private static double Pen(double size) => size <= 20 ? .17 : size <= 28 ? .13 : size <= 48 ? .085 : size <= 100 ? .06 : .044;
    private static Point[] Dot(Point at) => [at, at];

    private Point Heart(LanternPose pose) => Berry(pose with { Aside = 0, Hop = 0 });

    // The shadow of the sides. While the husk turns by a rib, the lines of the new place come in as the old ones go.
    private IEnumerable<LanternLine> Shades(LanternPose pose, double size)
    {
        var (big, pen, heart, spin) = (size > 100, Pen(size), Heart(pose), pose.Spin);
        return (spin != 0 ? [.. More, .. Halves] : Halves).SelectMany(half =>
            spin == 0 ? Side(half, Many(half, 0), 1) : Side(half, Many(half, 0), 1 - spin).Concat(Side(half, Many(half, 1), spin)));

        IEnumerable<LanternLine> Side((double Rib, double Fold) half, int many, double soft) => Enumerable.Range(1, many)
            .Select(i => Cut(v => Husk(Mix(half.Rib, half.Fold, i / (many + 1.0)), v, pose), 8, _ => pen * (big ? .36 : .5), heart, pose, soft));

        int Many((double Rib, double Fold) half, int turns)
        {
            var (a, b) = (half.Rib + turns * Rib, half.Fold + turns * Rib);
            if (Math.Max(Math.Abs(a), Math.Abs(b)) > 2.6 * Rib) return 0; // Behind the edge.
            // The fold is shaded as if it were deeper than it is, or the sides look flat.
            var (x1, z1, x2, z2) = (Math.Sin(a), Math.Cos(a), Math.Sin(b) * .74, Math.Cos(b) * .74);
            var side = b > a ? 1 : -1;
            var (nx, nz) = (side * (z1 - z2), side * (x2 - x1));
            var dark = Clamp(.62 - .62 * (nx * -.75 + nz * .66) / Math.Sqrt(nx * nx + nz * nz));
            return (int)Math.Round(big ? 1 + Math.Round(dark * 4) : dark * 1.6);
        }
    }

    // ---- An icon

    /// <summary>The lantern an icon opens into is a little smaller and lower, or its stem would not fit.</summary>
    public static (double Scale, double Down) InIcon => (.84, .06);

    /// <summary>From the icon at 0 to the lantern at 1, already through an ease. Every line and the gold go all the way.</summary>
    public LanternPicture Icon(RayIcon icon, double progress, LanternPose pose, double size)
    {
        var (small, down) = InIcon;
        Point Seat(Point p) => (p.X * small, p.Y * small + down);
        var from = outlines.GetOrAdd(icon.Id, _ => Read(icon, spec.Icons[icon.Id], ways));
        var (berry, pen, p) = (Berry(pose), Pen(Math.Max(29, size)), Clamp(progress));
        var home = Seat(berry);
        return new()
        {
            Heart = home,
            Lines = [.. p <= .6 ? [] : Shades(pose, Math.Max(29, size)).Select(line => line with { Points = [.. line.Points.Select(Seat)], Widths = [.. line.Widths.Select(width => width * small)], Soft = (p - .6) / .4 }),
                .. ways.Select((way, k) =>
            {
                var to = Walk(way, pose);
                return Flow(from.Lines[k], [.. to.Select(Seat)], to, berry, pose, p, Mix(from.Thin, small * pen * (way.IsStem ? 1.5 : way.IsRib ? 1 : .36), p), Mix(1, way.Soft, p));
            })],
            Gold = new([.. from.Gold.Select(path => path.Select(point => Mix(point, home, p)).ToArray())], Mix(from.GoldWidth, small * .5, p), from.Glint ? 1 : p),
        };
    }

    private static Point[] Walk(Way way, LanternPose pose) => [.. Enumerable.Range(0, Steps + 1).Select(i => way.At((double)i / Steps, pose))];

    private static LanternLine Flow(Point[] from, Point[] to, Point[] own, Point berry, LanternPose pose, double p, double width, double soft)
    {
        var lit = new double[Steps / Piece];
        for (var i = 0; i < lit.Length; i++) lit[i] = Shine(Far(own[i * Piece + 1], berry), pose) * p;
        return new([.. from.Select((point, i) => Mix(point, to[i], p))], lit, [width], soft, Piece);
    }

    private static Outline Read(RayIcon shape, LanternGather icon, Way[] ways)
    {
        var (box, pen) = (shape.Box ?? Icons.Common.Box, Icons.Common.Width);
        Point To(double x, double y) => ((x - box.Center[0]) / box.Radius, (y - box.Center[1]) / box.Radius);
        Point[] Line(double[][][] chain, double side = 1) => Even(chain.Select(piece => piece.Select(p => To(side * p[0], p[1])).ToArray()));
        var top = Dot(To(icon.Top[0], icon.Top[1]));
        var (right, left) = (Line(icon.Right), icon.Left is { } own ? Line(own) : Line(icon.Right, -1));
        return new([.. ways.Select(way => way.IsStem ? [.. Enumerable.Repeat(top[0], Steps + 1)]
                : Math.Abs(way.Turn) < .1 && icon.Seam is { } seam ? Line(way.Turn < 0 && icon.Other is { } other ? other : seam)
                : Math.Abs(way.Turn) < 1.1 && icon.Inner is { } inner ? way.Turn < 0 ? icon.InnerLeft is { } another ? Line(another) : Line(inner, -1) : Line(inner)
                : way.Turn < 0 ? left : right)],
            [.. icon.Gold.Select(path => Line(path))], pen / box.Radius, (icon.Width ?? pen * 1.5) / box.Radius, icon.Glint);
    }

    private static IEnumerable<Point[]> Straight(Point[] corners) => corners.Zip(corners.Skip(1), (a, b) => new[] { a, b });

    // Steps + 1 points along a chain of pieces; every corner is one of them, or it would be cut.
    private static Point[] Even(IEnumerable<Point[]> chain)
    {
        var pieces = chain.Select(piece => piece.Length == 3 ? piece : [piece[0], Mix(piece[0], piece[1], .5), piece[1]]).ToArray();
        var ends = new int[pieces.Length + 1];
        var (total, gone) = (pieces.Sum(Long), 0.0);
        for (var i = 0; i < pieces.Length; i++)
        {
            gone += Long(pieces[i]);
            ends[i + 1] = i == pieces.Length - 1 || total <= 0 ? Steps : (int)Math.Round(Steps * gone / total);
        }
        var line = new Point[Steps + 1];
        for (var i = 0; i < pieces.Length; i++)
            for (var k = ends[i]; k <= ends[i + 1]; k++)
            {
                var (p, t) = (pieces[i], ends[i + 1] == ends[i] ? 1 : (double)(k - ends[i]) / (ends[i + 1] - ends[i]));
                line[k] = (Quad(p[0].X, p[1].X, p[2].X, t), Quad(p[0].Y, p[1].Y, p[2].Y, t));
            }
        return line;

        static double Long(Point[] p) => (Far(p[0], p[2]) + Far(p[0], p[1]) + Far(p[1], p[2])) / 2;
    }

    // ---- A download

    public LanternPicture Download(LanternLoading state, double size)
    {
        var next = One(state, state.Kind, size);
        if (state.Swap >= 1) return next;
        var (old, p) = (One(state with { Drop = null }, state.Was, size), Clamp(state.Swap));
        Point[] Between(Point[] a, Point[] b) => [.. a.Select((point, i) => Mix(point, b[i], p))];
        return next with
        {
            Heart = Mix(old.Heart, next.Heart, p), Drop = null, Juice = Between(old.Juice!, next.Juice!),
            Gold = new([Between(old.Gold.Paths[0], next.Gold.Paths[0])], Mix(old.Gold.Width, next.Gold.Width, p), next.Gold.Glint),
            Lines = [.. next.Lines.Select((line, i) => old.Lines[i] is var was ? line with { Points = Between(was.Points, line.Points), Widths = [Mix(was.Widths[0], line.Widths[0], p)], Soft = Mix(was.Soft, line.Soft, p) } : line)],
        };
    }

    private LanternPicture One(LanternLoading state, LanternDownload kind, double size)
    {
        var (whole, back) = (kind == LanternDownload.Arrow, 1 - Clamp(state.Load)); // back: how much of a lantern it still is.
        var pose = LanternPose.Lit with { Light = state.Light };
        var (berry, pen, share) = (Berry(pose), Pen(Math.Max(29, size)), Clamp(state.Share));
        var busy = state.Drop != null && state.Load > .99 && share < .995;
        var t = busy ? state.Drop!.Value : 0;
        var (fall, wet) = (Math.Pow(Clamp((t - .35) / .35), 2), busy ? Clamp((t - .7) / .3) : 0);
        var dip = whole ? 0 : .03 * Math.Pow(Math.Sin(Math.PI * Clamp(t / .7)), 2); // The arrow gives a little when a drop leaves it.
        Point Seat(Point p) => whole ? (p.X * 1.15, p.Y * 1.15 + .36) : (p.X, p.Y + Middle + dip);
        static Point OnRing(double turn) => (Ring * Math.Sin(turn), Middle - Ring * Math.Cos(turn));

        var home = Draw(pose, size);
        var late = Clamp(whole ? (back - .92) / .08 : (back - .7) / .3);
        var shades = late <= 0 ? [] : Shades(pose, size).Select(line => line with { Soft = late });
        var lines = ways.Select(way =>
        {
            var (to, side) = (Walk(way, pose), way.Turn < 0 ? -1 : 1);
            var inner = !way.IsStem && (whole || Math.Abs(way.Turn) < 1.1);
            var from = way.IsStem && whole ? to : inner ? [.. (whole ? OpenArrow : HalfArrow).Select(p => Seat((side * p.X, p.Y)))]
                : Enumerable.Range(0, Steps + 1).Select(i => OnRing(way.IsStem ? 0 : side * Math.PI * i / Steps)).ToArray();
            var plain = inner || way.IsStem && whole ? 1 : .4;
            return Flow(from, to, to, berry, pose, back, Mix(way.IsStem && whole ? pen * 1.5 : .045, pen * (way.IsStem ? 1.5 : way.IsRib ? 1 : .36), back), Mix(plain, way.Soft, back));
        });

        var heart = Seat((0, whole ? .38 : .15));
        var gold = Enumerable.Range(0, 73).Select(i => Mix(whole || share < .004 ? heart : OnRing(Math.PI + Math.Tau * share * i / 72), berry, back)).ToArray();
        var top = whole ? Mix(.33, -.46, share) : Mix(-.46, .47, share);
        var wave = !busy || !whole && share > .97 ? 0 : whole ? .008 + (t > .7 ? .02 * (1 - wet) : 0) : .012;
        var filling = Filling(top, wave, t);
        var round = home.Gold.Width / 2;
        (Point, double, bool)? drop = null;
        if (busy)
        {
            var (start, end) = (whole ? -.39 : .6 + Middle + dip, whole ? Seat((0, top)).Y : Ring + Middle);
            if (t < .7) drop = ((0, Mix(start, end, fall)), .08 * Smooth(t / .35), true);
            else if (!whole) drop = ((0, end), Mix(.095, .055, Smooth(wet)), false);
        }
        return new()
        {
            Heart = Mix(whole ? Seat((0, .1)) : heart, berry, back), Calm = Mix(.35, 1, back),
            Lines = [.. shades, .. lines],
            Juice = [.. filling.Select((p, i) => Mix(Seat(p), (berry.X + round * Math.Sin(Math.Tau * i / filling.Length), berry.Y - round * Math.Cos(Math.Tau * i / filling.Length)), back))],
            Gold = new([gold], Mix(whole ? .04 : .12, home.Gold.Width, back), back), Drop = drop,
        };
    }

    // The filling of the arrow below its level: from the middle of the surface round to the tip and back.
    private static Point[] Filling(double top, double wave, double time)
    {
        static double Inside(double y) => y < .07 ? .088 : .35 * (.49 - y) / .42;
        double Surface(double x) => top + wave * Math.Sin(x * 22 + Math.Tau * time);
        var wide = Inside(top);
        IEnumerable<Point> Half(int side)
        {
            for (var i = 0; i < 8; i++) yield return (side * wide * i / 8, Surface(side * wide * i / 8));
            for (var i = 0; i < 33; i++) yield return (side * Inside(Mix(top, .49, i / 32.0)), i > 0 ? Mix(top, .49, i / 32.0) : Surface(side * wide));
        }
        return [.. Half(1), .. Half(-1).Reverse()];
    }
}
