using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace BusyGarden.Motion.Data;

/// <summary>How a line behaves while the flower opens: the dome parts, a side petal bends down, the front one unfolds towards us.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PetalPart>))]
public enum PetalPart { Dome, Side, Front }

/// <summary>
/// A petal is a surface: a few key veins, and any number of veins between them. A vein is a cubic curve of four points,
/// its other half comes by reflection. Middle: the first vein lies on the axis and is alone.
/// </summary>
public sealed record FlowerPetal
{
    public required PetalPart Part { get; init; }
    public bool Middle { get; init; }
    public required double[][][] Veins { get; init; }

    /// <summary>For every key vein its place on the side of the bud: half width of the bud there, from and to along its height.</summary>
    public required double[][] Bud { get; init; }
}

/// <summary>The bigger the flower, the more veins and the thinner they are.</summary>
public sealed record FlowerStep
{
    public required int UpTo { get; init; }
    public required int Rays { get; init; }

    /// <summary>For every petal, how many veins: with Middle they are counted beside the middle one.</summary>
    public required int[] Veins { get; init; }
    public required double Width { get; init; }
    public required double HeroWidth { get; init; }

    /// <summary>How thin the veins are in the bud, where they lie close.</summary>
    public required double Folded { get; init; }
}

/// <summary>Where the petals are fixed in the open flower and in the bud; the height is the bud's.</summary>
public sealed record FlowerOpening
{
    public required double[] Throat { get; init; }
    public required double[] Bud { get; init; }
    public double Height { get; init; }
}

/// <summary>Open: 0 is the bud, 1 the flower. Swing moves the side petals up and down, Lean bends the whole flower; both are angles.</summary>
public readonly record struct FlowerPose(double Open, double Swing = 0, double Lean = 0)
{
    public static readonly FlowerPose Rest = new(1);
}

/// <summary>The lines of one flower cut into rays once; every pose of it has the same rays in the same order.</summary>
internal sealed class PetalDrawing
{
    private delegate (double X, double Y) Way(double t);
    private sealed record Line(Way Flower, Way Bud, PetalPart Part, int Side, bool Hero, bool Still, double Width, double Folded);
    private readonly record struct Piece(Line Line, double From, double To);

    private static readonly ConditionalWeakTable<object, Dictionary<int, PetalDrawing>> Known = new();
    private readonly RayBox box;
    private readonly FlowerOpening opening;
    private readonly Piece[] pieces;

    /// <summary>For every ray: -1 and 1 for the left and the right side petal, otherwise 0.</summary>
    public int[] Sides { get; }

    private PetalDrawing(RayBox box, FlowerOpening opening, List<Line> lines, int count)
    {
        (this.box, this.opening) = (box, opening);
        var cuts = lines.Select(_ => 1).ToArray();
        double Own(int k)
        {
            var (a, b) = (lines[k].Flower(0), lines[k].Flower(1));
            return lines[k].Hero ? 0 : Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)) / cuts[k];
        }
        if (count > 0 && count < lines.Count) throw new ArgumentOutOfRangeException(nameof(count), $"Рисунку нужно хотя бы {lines.Count} лучей.");
        for (var spare = count - lines.Count; spare > 0; spare--)
        {
            var best = 0;
            for (var k = 1; k < cuts.Length; k++) if (Own(k) > Own(best) + 1e-9) best = k;
            cuts[best]++;
        }
        pieces = lines.SelectMany((line, k) => Enumerable.Range(0, cuts[k]).Select(j => new Piece(line, (double)j / cuts[k], (j + 1.0) / cuts[k]))).ToArray();
        if (count > 0)
            pieces = pieces.Select(piece => (Piece: piece, Ray: Ray(piece, FlowerPose.Rest))).OrderBy(p => Math.Round(RayLines.Place(p.Ray), 9))
                .ThenBy(p => p.Ray.X * p.Ray.X + p.Ray.Y * p.Ray.Y).Select(p => p.Piece).ToArray();
        Sides = pieces.Select(piece => piece.Line is { Part: PetalPart.Side, Hero: false } line ? line.Side : 0).ToArray();
    }

    public DataRay[] Rays(FlowerPose pose) => pieces.Select(piece => Ray(piece, pose)).ToArray();

    public static PetalDrawing Of(Flower flower, int count)
    {
        var known = Known.GetOrCreateValue(flower.Petals!);
        lock (known)
        {
            if (known.TryGetValue(count, out var drawing)) return drawing;
            var step = flower.Steps!.LastOrDefault(step => step.Rays <= count) ?? flower.Steps![0];
            var (box, opens, lines) = (flower.Box!, flower.Opens!, new List<Line>());
            for (var k = 0; k < flower.Petals!.Length; k++)
            {
                var (petal, veins) = (flower.Petals[k], step.Veins[k]);
                for (var j = petal.Middle ? 0 : 1; j <= veins; j++)
                {
                    var u = petal.Middle ? (double)j / veins : veins == 1 ? 0 : (j - 1.0) / (veins - 1);
                    var p = Between(petal.Veins.Select(vein => vein.SelectMany(point => point).ToArray()).ToArray(), u);
                    var bud = Between(petal.Bud, u);
                    Way open = t => (Cubic(p[0], p[2], p[4], p[6], t), Cubic(p[1], p[3], p[5], p[7], t));
                    Way shut = t =>
                    {
                        var along = bud[1] + (bud[2] - bud[1]) * t;
                        return (opens.Bud[0] - bud[0] * Math.Sin(Math.PI * Math.Pow(along, .8)), opens.Bud[1] - opens.Height * along);
                    };
                    foreach (var side in petal.Middle && j == 0 ? new[] { -1 } : [-1, 1])
                        lines.Add(new(Turned(open, box, side), Turned(shut, box, side), petal.Part, side, false, false, step.Width, step.Folded));
                }
            }
            lines.AddRange(Drawn(flower.Lines ?? [], box, line => line.Hero ? step.HeroWidth : step.Width));
            return known[count] = new(box, opens, lines, count);
        }
    }

    public static PetalDrawing Of(FlowerIcon icon)
    {
        var known = Known.GetOrCreateValue(icon);
        lock (known)
            return known.TryGetValue(0, out var drawing) ? drawing
                : known[0] = new(icon.Box, icon.Opens!, Drawn(icon.Lines, icon.Box, _ => icon.Width).ToList(), 0);
    }

    private static IEnumerable<Line> Drawn(IEnumerable<RayLine> lines, RayBox box, Func<RayLine, double> width) =>
        from line in lines
        from side in line.Mirror ? new[] { -1, 1 } : [-1]
        let open = Turned(Quadratic(line.Points), box, side)
        select new Line(open, line.Bud == null ? open : Turned(Quadratic(line.Bud), box, side), line.Part, side, line.Hero, line.Bud == null, width(line), 1);

    // Points are written for the left half.
    private static Way Turned(Way way, RayBox box, int side) => side < 0 ? way : t => { var (x, y) = way(t); return (2 * box.Center[0] - x, y); };

    private static Way Quadratic(double[][] p) => p.Length == 2
        ? t => (p[0][0] + (p[1][0] - p[0][0]) * t, p[0][1] + (p[1][1] - p[0][1]) * t)
        : t => ((1 - t) * (1 - t) * p[0][0] + 2 * (1 - t) * t * p[1][0] + t * t * p[2][0], (1 - t) * (1 - t) * p[0][1] + 2 * (1 - t) * t * p[1][1] + t * t * p[2][1]);

    private static double Cubic(double a, double b, double c, double d, double t) =>
        (1 - t) * (1 - t) * (1 - t) * a + 3 * (1 - t) * (1 - t) * t * b + 3 * (1 - t) * t * t * c + t * t * t * d;

    /// <summary>A smooth way through the keys (Catmull and Rom), u from 0 to 1.</summary>
    private static double[] Between(double[][] keys, double u)
    {
        var x = u * (keys.Length - 1);
        var i = Math.Clamp((int)x, 0, keys.Length - 2);
        var t = x - i;
        var (b, c) = (keys[i], keys[i + 1]);
        double Before(int k) => i > 0 ? keys[i - 1][k] : 2 * b[k] - c[k];
        double After(int k) => i + 2 < keys.Length ? keys[i + 2][k] : 2 * c[k] - b[k];
        return b.Select((v, k) => .5 * (2 * v + (c[k] - Before(k)) * t + (2 * Before(k) - 5 * v + 4 * c[k] - After(k)) * t * t
            + (3 * v - Before(k) - 3 * c[k] + After(k)) * t * t * t)).ToArray();
    }

    private static double Smooth(double t) => Math.Clamp(t, 0, 1) is var p ? p * p * (3 - 2 * p) : 0;
    private static double Mix(double a, double b, double p) => a + (b - a) * p;

    private DataRay Ray(Piece piece, FlowerPose pose)
    {
        var line = piece.Line;
        // The side petals go first, the dome follows; all of them arrive by the end.
        var share = line.Part switch
        {
            _ when pose.Open >= 1 => 1,
            PetalPart.Side => Smooth(pose.Open / .82),
            PetalPart.Front => Smooth((pose.Open - .12) / .8),
            _ => Smooth((pose.Open - .2) / .8),
        };
        var (a, m, b) = (At(piece.From), At((piece.From + piece.To) / 2), At(piece.To));
        var (x, y) = ((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var angle = Math.Atan2(dy, dx);
        return new(x, y, angle, Math.Sqrt(dx * dx + dy * dy) / 2, line.Width / box.Radius * Mix(line.Folded, 1, share),
            -(m.X - x) * Math.Sin(angle) + (m.Y - y) * Math.Cos(angle), RayPart.Petal, line.Hero);

        (double X, double Y) At(double t)
        {
            var (x, y) = Place(t);
            return ((x - box.Center[0]) / box.Radius, (y - box.Center[1]) / box.Radius);
        }

        (double X, double Y) Place(double t)
        {
            var to = line.Flower(t);
            var lean = line.Hero ? 0 : pose.Lean * t;
            var swing = line.Part == PetalPart.Side && !line.Hero ? pose.Swing * line.Side : 0;
            if (line.Still || share >= 1 && lean == 0 && swing == 0) return to;
            var from = line.Bud(t);
            var (bx, by, fx, fy) = (from.X - opening.Bud[0], from.Y - opening.Bud[1], to.X - opening.Throat[0], to.Y - opening.Throat[1]);
            var whole = Smooth(pose.Open);
            var (tx, ty) = (Mix(opening.Bud[0], opening.Throat[0], whole), Mix(opening.Bud[1], opening.Throat[1], whole));
            if (line.Hero || line.Part == PetalPart.Front) return (tx + Mix(bx, fx, share) - lean * .175 * box.Radius, ty + Mix(by, fy, share));
            var turn = Mix(Math.Atan2(bx, -by), Math.Atan2(fx, -fy), share) + swing + lean;
            var far = Mix(Math.Sqrt(bx * bx + by * by), Math.Sqrt(fx * fx + fy * fy), share);
            return (tx + far * Math.Sin(turn), ty - far * Math.Cos(turn));
        }
    }
}
