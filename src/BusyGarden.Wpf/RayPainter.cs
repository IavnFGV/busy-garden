using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using PairColors = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Wpf;

public sealed class RayPainter
{
    private readonly Dictionary<(Brush Brush, double Width), Pen> pens = [];
    private (Color First, Color Second, Color Hero) colors;
    private Brush? gradient, hero, still;
    private Color? rest;
    private double spread;

    /// <param name="outline">The color of a drawing in rest. Fill of a ray says how far it is on the way to the palette.</param>
    /// <param name="thinnest">No line is thinner at rest, in units of the window. In a flower the least is 1.</param>
    /// <param name="finest">The least width of a ray that has the color of the flower. The hero is never thinner than at rest.</param>
    /// <param name="reach">How far the colours go from the middle, in halves of the box: a name is wider than a flower.</param>
    public void Draw(DrawingContext canvas, Rect box, IEnumerable<RayStroke> rays,
        (Color First, Color Second, Color Hero) palette, Color? outline = null, double reach = 1, double thinnest = 1, double finest = 1)
    {
        if (box.Width <= 0 || box.Height <= 0) return;
        if (gradient == null || colors != palette || rest != outline || spread != reach)
        {
            colors = palette;
            rest = outline;
            still = outline is Color ink ? new SolidColorBrush(ink) : null;
            still?.Freeze();
            spread = reach;
            gradient = new LinearGradientBrush(colors.First, colors.Second, new Point(-reach, 0), new Point(reach, 0))
            { MappingMode = BrushMappingMode.Absolute };
            hero = new SolidColorBrush(colors.Hero);
            gradient.Freeze();
            hero.Freeze();
            pens.Clear();
        }
        var scale = Math.Min(box.Width, box.Height) / 2;
        if (scale <= 0) return;
        canvas.PushTransform(new TranslateTransform(box.X + box.Width / 2, box.Y + box.Height / 2));
        canvas.PushTransform(new ScaleTransform(scale, scale));
        // Rays that fade are drawn first and as one picture: each by itself would show dots where they touch.
        var all = rays as IReadOnlyList<RayStroke> ?? [.. rays];
        foreach (var opacity in all.Where(ray => ray.Opacity is > 0 and < 1).Select(ray => ray.Opacity).Distinct().ToArray())
        {
            canvas.PushOpacity(opacity);
            foreach (var ray in all) if (ray.Opacity == opacity) One(ray);
            canvas.Pop();
        }
        foreach (var ray in all) if (ray.Opacity >= 1) One(ray);
        canvas.Pop();
        canvas.Pop();

        void One(RayStroke ray)
        {
            if (ray.Width <= 0) return;
            var along = new Vector(Math.Cos(ray.Angle), Math.Sin(ray.Angle));
            var across = new Vector(-along.Y, along.X);
            Point At(double a, double b) => new Point(ray.X, ray.Y) + along * a + across * b;
            // A wedge or a fan is a filled shape. An open one may be as thin as many rays, or its wedges would run together.
            var shaped = RayShape.Needed(ray);
            var line = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var path = line.Open())
            {
                if (shaped)
                    foreach (var figure in RayShape.Of(ray, (thinnest + (Fine - thinnest) * (ray.Hero ? Math.Abs(ray.Fan) : still == null ? 1 : Math.Clamp(ray.Fill, 0, 1))) / scale))
                    {
                        path.BeginFigure(new Point(figure[0].X, figure[0].Y), true, true);
                        path.PolyLineTo([.. figure.Skip(1).Select(p => new Point(p.X, p.Y))], false, false);
                    }
                else
                {
                    path.BeginFigure(At(-ray.Half, 0), false, false);
                    if (ray.Across != 0 || ray.Along != 0) path.PolyLineTo([At(ray.Along, ray.Across), At(ray.Half, 0)], true, true);
                    else path.QuadraticBezierTo(At(0, 2 * ray.Bend), At(ray.Half, 0), true, false);
                }
            }
            line.Freeze();
            var fill = still == null ? 1 : Math.Clamp(ray.Fill, 0, 1);
            var width = Math.Max((ray.Hero ? thinnest : thinnest + (finest - thinnest) * fill) / scale, Math.Round(ray.Width, 3));
            // The colored ray grows over the still one: two half-transparent ones would let the window through.
            if (fill < 1) Stroke(still!, 1);
            if (fill <= 0) return;
            // One color for everything, as in high contrast or on a filled button, leaves no place for a rainbow.
            if (ray.Rainbow > 0 && !ray.Hero && colors.First != colors.Second) Line(RainbowPen(ray, width), fill);
            else Stroke((ray.Hero ? hero : gradient)!, fill);

            void Stroke(Brush brush, double share)
            {
                var key = (brush, Math.Round(width, 3));
                if (!pens.TryGetValue(key, out var pen))
                {
                    pen = new Pen(brush, key.Item2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                    pen.Freeze();
                    pens[key] = pen;
                }
                Line(pen, share);
            }

            void Line(Pen pen, double share)
            {
                if (share < 1) canvas.PushOpacity(share);
                canvas.DrawGeometry(shaped ? pen.Brush : null, shaped ? null : pen, line);
                if (share < 1) canvas.Pop();
            }
        }
    }

    /// <summary>In a small box many rays of a whole unit would run together into a spot.</summary>
    public static double Finest(int rays) => rays > RayIcon.BodyCount + 1 ? Fine : 1;
    private const double Fine = .45;

    private Pen RainbowPen(RayStroke ray, double width)
    {
        static Color Mix(Color a, Color b, double p) => Color.FromRgb((byte)Math.Round(a.R + (b.R - a.R) * p), (byte)Math.Round(a.G + (b.G - a.G) * p), (byte)Math.Round(a.B + (b.B - a.B) * p));
        var own = Mix(colors.First, colors.Second, Math.Clamp((ray.X / spread + 1) / 2, 0, 1));
        var rainbow = PairColors.Current.RainbowAt(ray.Hue);
        var brush = new SolidColorBrush(Mix(own, Color.FromRgb(rainbow.R, rainbow.G, rainbow.B), Math.Clamp(ray.Rainbow, 0, 1)));
        brush.Freeze();
        var pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }
}
