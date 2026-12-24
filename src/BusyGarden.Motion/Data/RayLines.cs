namespace BusyGarden.Motion.Data;

public enum RayPart { Petal, Stem }

/// <summary>
/// One ray in radiuses of the drawing, its center at 0,0, y down. Angle is the direction of the ray itself, Half its half length.
/// Bend is how far the middle of the ray stands off its chord, along (-sin Angle, cos Angle); a straight ray has 0.
/// Along and Across are the corner of a hero that has one, as of a tick, counted from the middle of the chord the same way.
/// Taper is how much wider the ray is at its end than at its start, Width is then the one in the middle.
/// Fan above zero says the ray is drawn as its Blades, told in its half lengths; at 1 the fan is open, at 0 it is closed into the ray itself.
/// </summary>
public readonly record struct DataRay(double X, double Y, double Angle, double Half, double Width, double Bend, RayPart Part, bool Hero,
    double Along = 0, double Across = 0, double Taper = 0, double Fan = 0, DataRay[]? Blades = null);

/// <summary>Where the numbers of a drawing lie: the point that is 0,0 and the length that is 1.</summary>
public sealed record RayBox
{
    public required double[] Center { get; init; }
    public required double Radius { get; init; }
}

/// <summary>Two points, or three when the line is bent: the middle one is the control point of a quadratic curve.</summary>
public sealed record RayLine
{
    public required double[][] Points { get; init; }

    /// <summary>One more line on the other side of the center of the box.</summary>
    public bool Mirror { get; init; }

    public bool Hero { get; init; }

    /// <summary>Only for the hero of an icon: its three points are two straight strokes, as of a tick, and not a curve.</summary>
    public bool Corner { get; init; }

    /// <summary>Only for an icon: a thicker line, for letters. Without it the width is the common one.</summary>
    public double? Width { get; init; }

    /// <summary>The same line in the bud, if the drawing opens.</summary>
    public double[][]? Bud { get; init; }

    /// <summary>How the line goes from the bud.</summary>
    public PetalPart Part { get; init; }
}

/// <summary>Any drawing of lines, a flower or a letter, as the number of rays asked for.</summary>
public static class RayLines
{
    /// <summary>Rays of every drawing are counted clockwise from here, so ray 5 of one is close to ray 5 of another.</summary>
    public const double FirstTurn = .625 - .5 / 24;

    /// <summary>The fewest rays: one for a line.</summary>
    public static int Fewest(IEnumerable<RayLine> lines) => lines.Sum(line => line.Mirror ? 2 : 1);

    /// <summary>One ray for a line, in the order of the lines.</summary>
    public static DataRay[] Whole(IEnumerable<RayLine> lines, RayBox box, double width) =>
        Unfold(lines, box, width).Select(line => line.Ray()).ToArray();

    /// <summary>
    /// Spare rays go one by one to the line whose pieces are the longest; pieces of one line touch and read as one.
    /// The hero is one thing and is never cut.
    /// </summary>
    public static DataRay[] Cut(IEnumerable<RayLine> lines, RayBox box, double width, int count)
    {
        var curves = Unfold(lines, box, width);
        if (count < curves.Count) throw new ArgumentOutOfRangeException(nameof(count), $"Рисунку нужно хотя бы {curves.Count} лучей.");
        var pieces = curves.Select(_ => 1).ToArray();
        for (var spare = count - curves.Count; spare > 0; spare--)
        {
            var (best, length) = (0, 0.0);
            for (var k = 0; k < curves.Count; k++)
            {
                var own = curves[k].Hero ? 0 : curves[k].Chord / pieces[k];
                if (own > length + 1e-9) (best, length) = (k, own); // Mirrored lines are equal: the first one wins everywhere.
            }
            pieces[best]++;
        }
        return curves.SelectMany((curve, k) => Enumerable.Range(0, pieces[k]).Select(j => curve.Part((double)j / pieces[k], (j + 1.0) / pieces[k]).Ray()))
            .OrderBy(ray => Math.Round(Place(ray), 9)).ThenBy(ray => ray.X * ray.X + ray.Y * ray.Y).ToArray();
    }

    private static List<Curve> Unfold(IEnumerable<RayLine> lines, RayBox box, double width)
    {
        var curves = new List<Curve>();
        foreach (var line in lines)
        {
            curves.Add(Curve.Of(line.Points, box, line.Width ?? width, line.Hero, line.Corner));
            if (line.Mirror) curves.Add(Curve.Of(line.Points.Select(p => new[] { 2 * box.Center[0] - p[0], p[1] }).ToArray(), box, line.Width ?? width, line.Hero, line.Corner));
        }
        return curves;
    }

    internal static double Place(DataRay ray)
    {
        var turn = Math.Atan2(ray.X, -ray.Y) / Math.Tau - FirstTurn;
        return turn - Math.Floor(turn);
    }

    private readonly record struct Curve(double X0, double Y0, double Xc, double Yc, double X1, double Y1, double Width, bool Hero, bool Corner)
    {
        public double Chord => Math.Sqrt((X1 - X0) * (X1 - X0) + (Y1 - Y0) * (Y1 - Y0));

        public static Curve Of(double[][] points, RayBox box, double width, bool hero, bool corner = false)
        {
            double At(int point, int axis) => (points[point][axis] - box.Center[axis]) / box.Radius;
            var last = points.Length - 1;
            double Middle(int axis) => last == 2 ? At(1, axis) : (At(0, axis) + At(1, axis)) / 2;
            return new(At(0, 0), At(0, 1), Middle(0), Middle(1), At(last, 0), At(last, 1), width / box.Radius, hero, corner);
        }

        public Curve Part(double from, double to)
        {
            var (a, c, b) = (At(from, from), At(from, to), At(to, to));
            return this with { X0 = a.X, Y0 = a.Y, Xc = c.X, Yc = c.Y, X1 = b.X, Y1 = b.Y };
        }

        // The blossom of the curve: its point for equal s and t, the control point of a part for its two ends.
        private (double X, double Y) At(double s, double t)
        {
            var (a, b, c) = ((1 - s) * (1 - t), (1 - s) * t + s * (1 - t), s * t);
            return (a * X0 + b * Xc + c * X1, a * Y0 + b * Yc + c * Y1);
        }

        public DataRay Ray()
        {
            var (x, y) = ((X0 + X1) / 2, (Y0 + Y1) / 2);
            var angle = Math.Atan2(Y1 - Y0, X1 - X0);
            var (along, across) = ((Xc - x) * Math.Cos(angle) + (Yc - y) * Math.Sin(angle), -(Xc - x) * Math.Sin(angle) + (Yc - y) * Math.Cos(angle));
            return Corner ? new(x, y, angle, Chord / 2, Width, 0, RayPart.Petal, Hero, along, across) : new(x, y, angle, Chord / 2, Width, across / 2, RayPart.Petal, Hero);
        }
    }
}
