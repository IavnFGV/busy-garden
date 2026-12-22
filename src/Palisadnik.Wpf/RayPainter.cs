using System.Windows;
using System.Windows.Media;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;

namespace Palisadnik.Wpf;

public sealed class RayPainter
{
    private readonly Dictionary<(Brush Brush, double Width), Pen> pens = [];
    private (Color First, Color Second, Color Hero) colors;
    private Brush? gradient, hero, still;
    private Color? rest;
    private double spread;

    /// <param name="outline">The color of a drawing in rest. Fill of a ray says how far it is on the way to the palette.</param>
    /// <param name="thinnest">No line is thinner at rest, in units of the window. In a flower the least is 1.</param>
    /// <param name="reach">How far the colours go from the middle, in halves of the box: a name is wider than a flower.</param>
    public void Draw(DrawingContext canvas, Rect box, IEnumerable<RayStroke> rays,
        (Color First, Color Second, Color Hero) palette, Color? outline = null, double reach = 1, double thinnest = 1)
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
        foreach (var ray in rays)
        {
            if (ray.Opacity <= 0 || ray.Width <= 0) continue;
            var along = new Vector(Math.Cos(ray.Angle), Math.Sin(ray.Angle));
            var across = new Vector(-along.Y, along.X);
            Point At(double a, double b) => new Point(ray.X, ray.Y) + along * a + across * b;
            var line = new StreamGeometry();
            using (var path = line.Open())
            {
                path.BeginFigure(At(-ray.Half, 0), false, false);
                path.QuadraticBezierTo(At(0, 2 * ray.Bend), At(ray.Half, 0), true, false);
            }
            line.Freeze();
            var fill = still == null ? 1 : Math.Clamp(ray.Fill, 0, 1);
            var width = Math.Max((thinnest + (1 - thinnest) * fill) / scale, Math.Round(ray.Width, 3));
            // The colored ray grows over the still one: two half-transparent ones would let the window through.
            if (fill < 1) Stroke(still!, 1);
            if (fill > 0) Stroke((ray.Hero ? hero : gradient)!, fill);

            void Stroke(Brush brush, double share)
            {
                var key = (brush, Math.Round(width, 3));
                if (!pens.TryGetValue(key, out var pen))
                {
                    pen = new Pen(brush, key.Item2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    pen.Freeze();
                    pens[key] = pen;
                }
                var opacity = Math.Clamp(ray.Opacity, 0, 1) * share;
                if (opacity < 1) canvas.PushOpacity(opacity);
                canvas.DrawGeometry(null, pen, line);
                if (opacity < 1) canvas.Pop();
            }
        }
        canvas.Pop();
        canvas.Pop();
    }
}
