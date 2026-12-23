using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>Draws a flower with a light inside: the glow, the lines, the filling of the arrow, the berry. RayPainter does the same for flowers of rays.</summary>
public sealed class LanternPainter
{
    /// <summary>Half of the square of a sign in units of the flower: the berry on the ground is inside too.</summary>
    private const double Whole = 1.42, Near = 1.16;
    private const int Many = 2000;
    private readonly Dictionary<(uint Color, int Width), Pen> pens = [];
    private readonly Dictionary<uint, Brush> brushes = [];
    private readonly Dictionary<(uint Color, int Power), Brush> glows = [];

    /// <param name="Ink">The color of an icon at rest. Its lightness says which light the lantern has.</param>
    public readonly record struct Colors(Color First, Color Second, Color Hero, Color Ink, FlowerLantern Lantern)
    {
        internal bool Plain => First == Second && Hero == First; // High contrast or a filled button: one color for everything and no glow.
        internal LanternLight Light => Lantern.In(.299 * Ink.R + .587 * Ink.G + .114 * Ink.B > 128);
    }

    /// <summary>The sign of a program: a large one with place for the fallen berry, a small one as large as it can be.</summary>
    public void Sign(DrawingContext canvas, Rect box, Lantern lantern, LanternScene scene, Colors colors)
    {
        var size = Math.Min(box.Width, box.Height);
        if (size <= 0) return;
        var middle = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
        var pose = scene.Pose;
        var picture = scene.Loading is { } loading ? lantern.Download(loading, size) : lantern.Draw(pose, size);
        if (size < 30)
        {
            var near = size / 2 / Near * (1 - .16 * pose.Berry); // With the berry on the ground it is taller.
            Draw(canvas, middle + new Vector(pose.X, pose.Y - .14 * pose.Berry) * near, near, picture, colors, pose.Light);
            return;
        }
        var unit = size / 2 / Whole;
        Draw(canvas, middle + new Vector(pose.X, pose.Y - .04) * unit, unit, picture, colors, scene.Loading?.Light ?? pose.Light);
    }

    /// <summary>From the size and the place an icon gives it to those of the header.</summary>
    internal void Land(DrawingContext canvas, Rect box, Lantern lantern, LanternPose pose, Colors colors, double progress, double size)
    {
        var half = Math.Min(box.Width, box.Height) / 2;
        var unit = half * RaySignShape.Mix(Lantern.InIcon.Scale, 1 / Whole, progress);
        var down = RaySignShape.Mix(Lantern.InIcon.Down * half, -.04 * unit, progress);
        Draw(canvas, new Point(box.X + box.Width / 2, box.Y + box.Height / 2 + down), unit, lantern.Draw(pose, size), colors, pose.Light);
    }

    /// <summary>For the taskbar and the clock, in the colors of the taskbar.</summary>
    public static DrawIcon Icon(Flower flower, Func<LanternPose> pose) => (canvas, size) =>
    {
        if (Lantern.Of(flower) is not { } lantern || Theme.Current is not { } theme) return;
        var (first, second, hero) = theme.IconColors;
        new LanternPainter().Sign(canvas, new Rect(0, 0, size, size), lantern, new(pose()),
            new(first, second, hero, Theme.TaskbarDark ? System.Windows.Media.Colors.White : System.Windows.Media.Colors.Black, flower.Lantern!));
    };

    /// <param name="unit">Units of the window in one unit of the flower.</param>
    /// <param name="inked">How far it is on the way to an icon: 1 has the color of the text and only the gold is gold.</param>
    public void Draw(DrawingContext canvas, Point middle, double unit, LanternPicture picture, Colors colors, double light, double inked = 0)
    {
        if (pens.Count > Many) pens.Clear();
        if (brushes.Count > Many) brushes.Clear();
        var (look, plain) = (colors.Light, colors.Plain);
        var (glow, grey) = (Theme.Color(look.Glow), plain ? colors.Hero : Theme.Color(look.Grey));
        Point At((double X, double Y) p) => new(middle.X + p.X * unit, middle.Y + p.Y * unit);
        var gold = Mix(colors.Hero, grey, 1 - light);

        var power = plain ? 0 : light * (1 - inked) * look.Strength * picture.Calm;
        if (power > .01)
        {
            var reach = unit * (unit < 13 ? .8 : 1.12 * RaySignShape.Mix(.65, 1, picture.Calm));
            canvas.DrawEllipse(Glow(glow, power), null, At(picture.Heart), reach, reach);
        }

        foreach (var layer in picture.Lines.GroupBy(line => Math.Round(line.Soft, 3)))
        {
            if (layer.Key <= 0) continue;
            if (layer.Key < 1) canvas.PushOpacity(layer.Key);
            Lines(layer);
            if (layer.Key < 1) canvas.Pop();
        }

        if (picture.Juice is { } juice)
            canvas.DrawGeometry(Fill(gold), null, Path([juice], true));

        var width = Math.Max(picture.Gold.Width * unit, 1.5);
        canvas.DrawGeometry(null, PenOf(gold, width), Path(picture.Gold.Paths, false));
        if (picture.Gold.Glint > .5 && !plain)
        {
            var spot = At(picture.Gold.Paths[0][0]) + new Vector(-.15, -.17) * picture.Gold.Width * unit;
            Glint(spot, Math.Max(picture.Gold.Width * unit * .14, .5), (picture.Gold.Glint - .5) * 2 * .9 * RaySignShape.Mix(.45, 1, light));
        }
        if (picture.Drop is not { } drop) return;
        canvas.DrawEllipse(Fill(colors.Hero), null, At(drop.At), drop.Radius * unit, drop.Radius * unit);
        if (drop.Shines && !plain) Glint(At(drop.At) - new Vector(.25, .25) * drop.Radius * unit, drop.Radius * .34 * unit, .85);

        void Glint(Point at, double radius, double strength)
        {
            canvas.PushOpacity(strength);
            canvas.DrawEllipse(Fill(Theme.Color(colors.Lantern.Glint)), null, at, radius, radius);
            canvas.Pop();
        }

        // Pieces of one pen are one figure: a sign has hundreds of them.
        void Lines(IEnumerable<LanternLine> lines)
        {
            var least = RaySignShape.Mix(.75, 1.5, inked);
            var order = new List<(Pen Pen, StreamGeometry Shape, StreamGeometryContext Path)>();
            var found = new Dictionary<Pen, StreamGeometryContext>();
            foreach (var line in lines)
            {
                Pen? last = null;
                StreamGeometryContext path = null!;
                for (int i = 0, k = 0; i < line.Points.Length - 1; i += line.Step, k++)
                {
                    var lit = line.Lit[k];
                    var color = Mix(Mix(colors.First, colors.Second, (line.Points[i + line.Step / 2].X + 1) / 2), colors.Hero, lit);
                    color = Mix(Mix(color, grey, (1 - light) * (1 - lit) * .8 * (1 - inked)), colors.Ink, inked);
                    var pen = PenOf(color, Math.Max(line.Widths[Math.Min(k, line.Widths.Length - 1)] * unit, least));
                    if (pen != last)
                    {
                        if (!found.TryGetValue(pen, out path!))
                        {
                            var shape = new StreamGeometry();
                            found[pen] = path = shape.Open();
                            order.Add((pen, shape, path));
                        }
                        path.BeginFigure(At(line.Points[i]), false, false);
                        last = pen;
                    }
                    for (var j = 1; j <= line.Step; j++) path.LineTo(At(line.Points[i + j]), true, true);
                }
            }
            foreach (var (pen, shape, path) in order)
            {
                path.Close();
                shape.Freeze();
                canvas.DrawGeometry(null, pen, shape);
            }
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

    private static Color Mix(Color a, Color b, double p)
    {
        p = Math.Clamp(p, 0, 1);
        return Color.FromRgb((byte)Math.Round(a.R + (b.R - a.R) * p), (byte)Math.Round(a.G + (b.G - a.G) * p), (byte)Math.Round(a.B + (b.B - a.B) * p));
    }

    // While it moves, there would be a new color in every frame: neighbours look the same and share one pen.
    private static uint Near4(Color color) => (uint)((color.R & 0xFC) << 16 | (color.G & 0xFC) << 8 | color.B & 0xFC);
    private static Color Back(uint color) => Color.FromRgb((byte)(color >> 16 | color >> 22 & 3), (byte)(color >> 8 | color >> 14 & 3), (byte)(color | color >> 6 & 3));

    private Brush Fill(Color color)
    {
        var key = Near4(color);
        if (brushes.TryGetValue(key, out var brush)) return brush;
        brush = new SolidColorBrush(Back(key));
        brush.Freeze();
        return brushes[key] = brush;
    }

    private Pen PenOf(Color color, double width)
    {
        var key = (Near4(color), (int)Math.Round(width * 16));
        if (pens.TryGetValue(key, out var pen)) return pen;
        pen = new Pen(Fill(color), key.Item2 / 16.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pens[key] = pen;
    }

    private Brush Glow(Color color, double power)
    {
        var key = (Near4(color), (int)Math.Round(power * 100));
        if (glows.TryGetValue(key, out var brush)) return brush;
        Color Of(double share) => Color.FromArgb((byte)Math.Round(255 * Math.Clamp(share * power, 0, 1)), color.R, color.G, color.B);
        brush = new RadialGradientBrush(new GradientStopCollection { new(Of(.95), .05), new(Of(.6), .29), new(Of(.25), .57), new(Of(0), 1) });
        brush.Freeze();
        return glows[key] = brush;
    }
}
