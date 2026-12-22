using System.Windows;
using System.Windows.Media;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;

namespace Palisadnik.Wpf;

public sealed class RayPainter
{
    private readonly Dictionary<(bool Hero, double Width), Pen> pens = [];
    private (Color First, Color Second, Color Hero) colors;
    private Brush? gradient, hero;
    private double spread;

    /// <param name="reach">How far the colours go from the middle, in halves of the box: a name is wider than a flower.</param>
    public void Draw(DrawingContext canvas, Rect box, IEnumerable<RayStroke> rays,
        (Color First, Color Second, Color Hero) palette, Color? outline = null, double reach = 1)
    {
        if (box.Width <= 0 || box.Height <= 0) return;
        var effective = outline is Color ink ? (ink, ink, ink) : palette;
        if (gradient == null || colors != effective || spread != reach)
        {
            colors = effective;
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
            var width = Math.Max(1 / scale, Math.Round(ray.Width, 3));
            var key = (ray.Hero, width);
            if (!pens.TryGetValue(key, out var pen))
            {
                pen = new Pen(ray.Hero ? hero : gradient, width)
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                pen.Freeze();
                pens[key] = pen;
            }
            canvas.PushOpacity(Math.Clamp(ray.Opacity, 0, 1));
            canvas.DrawGeometry(null, pen, line);
            canvas.Pop();
        }
        canvas.Pop();
        canvas.Pop();
    }
}
