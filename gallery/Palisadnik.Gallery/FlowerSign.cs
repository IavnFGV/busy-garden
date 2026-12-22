using System.Windows;
using System.Windows.Media;
using Palisadnik.Motion.Data;

namespace Palisadnik.Gallery;

/// <summary>A flower that stands still, straight from data/flowers. The engine of rays takes its place later.</summary>
internal sealed class FlowerSign : FrameworkElement
{
    private static readonly DependencyProperty First = Brush("First"), Second = Brush("Second"), HeroBrush = Brush("HeroBrush");

    public FlowerSign()
    {
        SetResourceReference(First, "Others");
        SetResourceReference(Second, "Accent");
        SetResourceReference(HeroBrush, "Hero");
    }

    protected override void OnRender(DrawingContext canvas)
    {
        Color Of(DependencyProperty property) => (GetValue(property) as SolidColorBrush)?.Color ?? default;
        var size = Math.Min(ActualWidth, ActualHeight);
        Draw(canvas, size, size < 30 ? Flower.Get("iris").Icon((int)size) : Flower.Get("iris").Rays(23), (Of(First), Of(Second), Of(HeroBrush)));
    }

    internal static void DrawIcon(DrawingContext canvas, int size, (Color, Color, Color) colors) =>
        Draw(canvas, size, Flower.Get("iris").Icon(size), colors);

    private static void Draw(DrawingContext canvas, double size, DataRay[] rays, (Color First, Color Second, Color Hero) colors)
    {
        var half = size / 2;
        var fill = new LinearGradientBrush(colors.First, colors.Second, new Point(0, 0), new Point(size, 0)) { MappingMode = BrushMappingMode.Absolute };
        // The stem goes past the ring, so a whole flower is a little smaller than its box.
        var scale = rays.Any(ray => ray.Part == RayPart.Stem) ? half * .86 : half;
        foreach (var ray in rays)
        {
            var (along, across) = (new Vector(Math.Cos(ray.Angle), Math.Sin(ray.Angle)), new Vector(-Math.Sin(ray.Angle), Math.Cos(ray.Angle)));
            Point At(double a, double b) => new Point(half + ray.X * scale, half + ray.Y * scale) + along * (a * scale) + across * (b * scale);
            var line = new StreamGeometry();
            using (var pen = line.Open())
            {
                pen.BeginFigure(At(-ray.Half, 0), false, false);
                pen.QuadraticBezierTo(At(0, 2 * ray.Bend), At(ray.Half, 0), true, false);
            }
            canvas.DrawGeometry(null, new Pen(ray.Hero ? new SolidColorBrush(colors.Hero) : fill, ray.Width * scale)
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, line);
        }
    }

    private static DependencyProperty Brush(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(FlowerSign),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
}
