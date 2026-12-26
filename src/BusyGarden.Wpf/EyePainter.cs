using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>Draws a flower with an eye: the lines, the yellow and the pupil under the lid, the lid. RayPainter does the same for flowers of rays.</summary>
public static class EyePainter
{
    /// <param name="Ink">The color of an icon at rest.</param>
    /// <param name="Pupil">The own color of the pupil, from the flower.</param>
    public readonly record struct Colors(Color First, Color Second, Color Hero, Color Ink, Color Pupil)
    {
        internal bool Plain => First == Second && Hero == First; // High contrast or a filled button: the pupil is a hole, or it would be lost.
    }

    /// <summary>For the taskbar and the clock, in the colors of the taskbar.</summary>
    public static DrawIcon Icon(Flower flower, Func<EyePose> pose) => (canvas, size) =>
    {
        if (Eye.Of(flower) is not { } eye || Theme.Current is not { } theme) return;
        var (first, second, hero) = theme.IconColors;
        Draw(canvas, new Rect(0, 0, size, size), eye.Draw(pose(), size), new(first, second, hero, first, Theme.Color(flower.Eye!.Ink)));
    };

    public static void Draw(DrawingContext canvas, Rect box, EyePicture picture, Colors colors)
    {
        var half = Math.Min(box.Width, box.Height) / 2;
        if (half <= 0) return;
        var (unit, x, y) = (half / picture.Reach, box.X + box.Width / 2, box.Y + box.Height / 2);
        Point At((double X, double Y) p) => new(x + p.X * unit, y + p.Y * unit);

        var brush = new LinearGradientBrush(Mix(colors.Ink, colors.First, picture.Share), Mix(colors.Ink, colors.Second, picture.Share), At((-1, 0)), At((1, 0))) { MappingMode = BrushMappingMode.Absolute };
        brush.Freeze();
        // Pieces of one width are one figure: a large flower has hundreds of them.
        foreach (var same in picture.Lines.GroupBy(line => line.Width))
            canvas.DrawGeometry(null, PenOf(brush, same.Key), Path(same.Select(line => line.Points), false));

        var (gold, pupil) = (picture.Gold, picture.Pupil);
        var seen = pupil.Radius > 0;
        canvas.PushClip(colors.Plain && seen && gold.Hole.Radius <= 0 ? Without(Path([picture.Veil], true), Disc(pupil)) : Path([picture.Veil], true));
        var hero = Solid(colors.Hero);
        if (gold.Line is { } line) canvas.DrawGeometry(null, PenOf(hero, line.Width), Path([line.Points], false));
        else canvas.DrawGeometry(hero, null, gold.Hole.Radius > 0 ? Without(Disc(gold.Spot), Disc(gold.Hole)) : Disc(gold.Spot));
        if (seen && !colors.Plain) canvas.DrawGeometry(Solid(Mix(colors.Ink, colors.Pupil, picture.Dark)), null, Disc(pupil));
        canvas.Pop();

        canvas.DrawGeometry(null, PenOf(brush, picture.Lid.Width), Path([picture.Lid.Points], false));

        Pen PenOf(Brush color, double width)
        {
            var pen = new Pen(color, width * unit) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            pen.Freeze();
            return pen;
        }

        Geometry Disc(EyeDisc disc)
        {
            var round = new EllipseGeometry(At((disc.X, disc.Y)), disc.Radius * unit, disc.Radius * unit);
            round.Freeze();
            return round;
        }

        StreamGeometry Path(IEnumerable<(double X, double Y)[]> figures, bool closed)
        {
            var shape = new StreamGeometry();
            using (var path = shape.Open())
                foreach (var figure in figures)
                {
                    path.BeginFigure(At(figure[0]), closed, closed);
                    foreach (var point in figure.Skip(1)) path.LineTo(At(point), true, true);
                    if (!closed) path.LineTo(At(figure[^1]) + new Vector(.01, 0), true, true); // A line without length would have no ends.
                }
            shape.Freeze();
            return shape;
        }
    }

    /// <summary>A drop on its way into the eye, with its tail up.</summary>
    internal static void Drop(DrawingContext canvas, Point at, double radius, LiveSign.Look look)
    {
        if (radius <= .1) return;
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(at - new Vector(0, radius * 2.1), true, true);
            path.QuadraticBezierTo(at + new Vector(radius, -radius * .7), at + new Vector(radius, 0), false, true);
            path.ArcTo(at - new Vector(radius, 0), new Size(radius, radius), 0, true, SweepDirection.Clockwise, false, true);
            path.QuadraticBezierTo(at + new Vector(-radius, -radius * .7), at - new Vector(0, radius * 2.1), false, true);
        }
        shape.Freeze();
        canvas.DrawGeometry(Solid(look.Second), null, shape);
    }

    private static Geometry Without(Geometry whole, Geometry hole)
    {
        var left = new CombinedGeometry(GeometryCombineMode.Exclude, whole, hole);
        left.Freeze();
        return left;
    }

    private static SolidColorBrush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Color Mix(Color a, Color b, double p)
    {
        p = Math.Clamp(p, 0, 1);
        return Color.FromRgb((byte)Math.Round(a.R + (b.R - a.R) * p), (byte)Math.Round(a.G + (b.G - a.G) * p), (byte)Math.Round(a.B + (b.B - a.B) * p));
    }
}
