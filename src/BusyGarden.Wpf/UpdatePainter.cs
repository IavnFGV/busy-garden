using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;

namespace BusyGarden.Wpf;

/// <summary>A download shown by a flower that has no way of its own: it has gathered into its icon of an update, the ring is colored clockwise and the arrow nods.</summary>
internal static class UpdatePainter
{
    // In units of the icon: the arrow is inside of this circle, the ring outside.
    internal const double Inside = .54;
    private const double Nod = .07, Pale = .3;

    /// <summary>How much thicker the lines are than in an icon: here it is the picture of the page and not a sign near a word.</summary>
    internal static double Bold(double load) => RaySignShape.Mix(1, 2.6, load);

    /// <param name="unit">Units of the window in one unit of the icon.</param>
    /// <param name="draw">The flower on its way to the icon, in these colors.</param>
    internal static void Arrow(DrawingContext canvas, Rect box, LanternLoading loading, double unit, LiveSign.Look look, Action<LiveSign.Look> draw) =>
        Around(canvas, box, loading, Inside * unit, look, draw, loading.Drop is { } t ? Nod * unit * Math.Pow(Math.Sin(Math.PI * t), 2) : 0);

    /// <summary>What is outside of the middle is colored clockwise, as far as the file is there.</summary>
    /// <param name="inside">The radius of the middle, in units of the window. It always has its colors.</param>
    /// <param name="nod">How far down the middle has moved.</param>
    internal static void Around(DrawingContext canvas, Rect box, LanternLoading loading, double inside, LiveSign.Look look, Action<LiveSign.Look> draw, double nod = 0)
    {
        var middle = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
        var far = box.Width + box.Height;
        var arrow = new EllipseGeometry(middle, inside, inside);
        // On the way the color leaves the ring step by step, or the picture would jump.
        var there = RaySignShape.Mix(1, loading.Share, loading.Load);
        var ready = Sector(middle, far, there);
        var plain = new LiveSign.Look(look.Ink, look.Ink, look.Ink, look.Ink);

        if (there < 1) Part(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(middle.X - far, middle.Y - far, far * 2, far * 2)), new CombinedGeometry(GeometryCombineMode.Union, ready, arrow)), plain, Pale);
        if (there > 0) Part(new CombinedGeometry(GeometryCombineMode.Exclude, ready, arrow), look, 1);
        Part(arrow, look, 1, nod);

        void Part(Geometry clip, LiveSign.Look colors, double opacity, double down = 0)
        {
            clip.Freeze();
            canvas.PushClip(clip);
            canvas.PushOpacity(opacity);
            canvas.PushTransform(new TranslateTransform(0, down));
            draw(colors);
            canvas.Pop();
            canvas.Pop();
            canvas.Pop();
        }
    }

    /// <summary>From the top clockwise.</summary>
    private static Geometry Sector(Point middle, double radius, double share)
    {
        if (share <= 0) return Geometry.Empty.Clone();
        if (share >= 1) return new EllipseGeometry(middle, radius, radius);
        var angle = Math.Tau * share;
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(middle, true, true);
            path.LineTo(middle + new Vector(0, -radius), false, false);
            path.ArcTo(middle + new Vector(Math.Sin(angle), -Math.Cos(angle)) * radius, new Size(radius, radius), 0, share > .5, SweepDirection.Clockwise, false, false);
        }
        return shape;
    }
}
