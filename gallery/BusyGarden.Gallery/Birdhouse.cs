using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Colors = BusyGarden.Motion.Data.Colors;
using static System.Math;

namespace BusyGarden.Gallery;

/// <summary>
/// The sign of the library itself: a birdhouse with everybody at home. The programs have flowers, this window has none of its own.
/// The box is 100 by 100. The house has the colors of the theme, each guest has a color of the family.
/// </summary>
internal static class Birdhouse
{
    /// <summary>Below this size the guests are dots: in thin lines they cannot be told apart.</summary>
    internal const double Full = 30;

    internal enum Paint { House, Bird, Beetle, Petal, Hero }

    private readonly record struct Line(Point From, Point Over, Point To, double Width, Paint Paint = Paint.House, double Opacity = 1);

    /// <param name="size">In units of the window; chooses the drawing.</param>
    /// <param name="open">0 – at rest, 1 – everybody moves.</param>
    /// <param name="seconds">Since the mouse came.</param>
    internal static void Draw(DrawingContext canvas, Rect box, double size, (Color First, Color Second, Color Hero) house, bool dark, bool contrast,
        double open = 0, double seconds = 0)
    {
        var scale = Min(box.Width, box.Height) / 100;
        if (scale <= 0) return;
        var gradient = new LinearGradientBrush(house.First, house.Second, new Point(5, 0), new Point(95, 0)) { MappingMode = BrushMappingMode.Absolute };
        var brushes = Brushes(gradient, dark, contrast);
        canvas.PushTransform(new TranslateTransform(box.X + (box.Width - 100 * scale) / 2, box.Y + (box.Height - 100 * scale) / 2));
        canvas.PushTransform(new ScaleTransform(scale, scale));
        Lines(canvas, size < Full ? Small(size) : Whole(open, seconds), brushes);
        canvas.Pop();
        canvas.Pop();
    }

    /// <summary>An update is being installed: the house is put together from its boards, then everybody moves in. At the end all leave the way they came, the last one first, and it begins again.</summary>
    /// <param name="moment">From 0 to 1, the whole round.</param>
    internal static void Install(DrawingContext canvas, Rect box, (Color First, Color Second, Color Hero) house, bool dark, bool contrast, double moment)
    {
        var scale = Min(box.Width, box.Height) / 100;
        var brushes = Brushes(new LinearGradientBrush(house.First, house.Second, new Point(5, 0), new Point(95, 0)) { MappingMode = BrushMappingMode.Absolute }, dark, contrast);
        canvas.PushTransform(new TranslateTransform(box.X + (box.Width - 100 * scale) / 2, box.Y + (box.Height - 100 * scale) / 2));
        canvas.PushTransform(new ScaleTransform(scale, scale));
        canvas.PushClip(new RectangleGeometry(new Rect(-50, -50, 200, 145.7))); // The flowers come out of the ground.
        var wave = Sin(Tau * moment * 4);
        Lines(canvas, [Straight(20, 94, 82, 94, 3.4), Straight(50, 75, 50, 93, 5.4)], brushes);
        Part(0, 0, -34, 0, Straight(33, 70, 67, 70, 5.4));
        Part(.06, -26, -14, -30, Straight(29, 44, 29, 66, 5.4));
        Part(.12, 26, -14, 30, Straight(71, 44, 71, 66, 5.4));
        Part(.18, -10, -10, -12, Straight(20, 40, 47, 16, 5.4));
        Part(.24, 10, -10, 12, Straight(53, 16, 80, 40, 5.4));
        Part(.32, 0, 0, 0, [.. Circle(50, 49, 10, 10, 3.4, Paint.House).Select(line => line with { Opacity = .6 })]);
        Part(.40, 0, 14, 0, [.. Flower(30, 80, 8, 8, 3.4, Paint.Petal, .2 * wave), Straight(30, 93, 30, 86, 3.4)]);
        Part(.44, 0, 14, 0, [.. Flower(72, 83, 7, 12, 2.2, Paint.Bird, -.2 * wave), Straight(72, 93, 72, 88, 3.4)]);
        Part(.48, 28, -14, 0, [.. Bird(52, 49, .85)]);
        Part(.54, 22, 18, 0, [.. Beetle(68, 24, .727)]);
        Part(.58, -26, 10, 0, [.. Bee(20, 27 + 2 * wave, Sin(Tau * moment * 20))]);
        canvas.Pop();
        canvas.Pop();
        canvas.Pop();

        // Comes from aside to its place, stays there and goes back.
        void Part(double from, double x, double y, double turn, params Line[] lines)
        {
            var come = Smooth((moment - from) / .14) * (1 - Smooth((moment - .82 - (.58 - from) * .14) / .09));
            if (come <= 0) return;
            canvas.PushOpacity(Min(1, come * 1.6));
            canvas.PushTransform(new TranslateTransform(x * (1 - come), y * (1 - come)));
            canvas.PushTransform(new RotateTransform(turn * (1 - come), 50, 50));
            Lines(canvas, lines, brushes);
            canvas.Pop();
            canvas.Pop();
            canvas.Pop();
        }
    }

    private static double Smooth(double t) => (t = Clamp(t, 0, 1)) * t * (3 - 2 * t);

    private static void Lines(DrawingContext canvas, IEnumerable<Line> lines, Dictionary<Paint, Brush> brushes)
    {
        foreach (var line in lines)
        {
            var path = new StreamGeometry();
            using (var to = path.Open())
            {
                to.BeginFigure(line.From, false, false);
                to.QuadraticBezierTo(line.Over, line.To, true, false);
            }
            if (line.Opacity < 1) canvas.PushOpacity(line.Opacity);
            canvas.DrawGeometry(null, new Pen(brushes[line.Paint], line.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, path);
            if (line.Opacity < 1) canvas.Pop();
        }
    }

    /// <summary>The house has the colors of the theme, each guest has a color of the family.</summary>
    internal static Dictionary<Paint, Brush> Brushes(Brush house, bool dark, bool contrast)
    {
        Brush Of(string pair, bool hero = false)
        {
            if (contrast) return house;
            return new SolidColorBrush(Theme.Color(hero ? BusyGarden.Motion.Data.Flower.Get(pair).HeroColor!.In(dark) : Colors.Current.Pair(pair).In(dark).Accent));
        }
        return new() { [Paint.House] = house, [Paint.Bird] = Of("iris"), [Paint.Beetle] = Of("old"), [Paint.Petal] = Of("berry"), [Paint.Hero] = Of("iris", hero: true) };
    }

    private static IEnumerable<Line> Whole(double open, double s)
    {
        var along = .32 + .45 * Sin(s * .9) * open;
        return
        [
            Straight(20, 40, 47, 16, 5.4), Straight(53, 16, 80, 40, 5.4), Straight(29, 44, 29, 66, 5.4), Straight(71, 44, 71, 66, 5.4),
            Straight(33, 70, 67, 70, 5.4), Straight(50, 75, 50, 93, 5.4), Straight(20, 94, 82, 94, 3.4),
            .. Circle(50, 49, 10, 10, 3.4, Paint.House).Select(line => line with { Opacity = .6 }),
            .. Bird(Mix(51, 58, open), 49 + Sin(s * 5) * open, Mix(.8, 1, open)),
            .. Beetle(Mix(53, 80, along) + 3, Mix(16, 40, along) - 5, .727),
            .. Bee(Mix(20, 17 + 7 * Cos(s * 2), open), Mix(28, 24 + 6 * Sin(s * 2), open), Sin(s * 30) * open),
            Straight(30, 93, 30, 86, 3.4), .. Flower(30, 80, 8, 8, 3.4, Paint.Petal, Sin(s * 2) * .2 * open),
            Straight(72, 93, 72, 88, 3.4), .. Flower(72, 83, 7, 12, 2.2, Paint.Bird, Sin(s * 2 + 1) * .2 * open),
        ];
    }

    private static IEnumerable<Line> Small(double size)
    {
        var tiny = size < 20;
        var width = tiny ? 10 : 7;
        Line[] house =
        [
            Straight(14, 42, 46, 12, width), Straight(54, 12, 86, 42, width), Straight(26, 48, 26, 72, width), Straight(74, 48, 74, 72, width),
            Straight(26, 76, 74, 76, width), Straight(50, 80, 50, 94, width), Dot(50, 51, tiny ? 17 : 14, Paint.Hero),
        ];
        return tiny ? house : [.. house, Dot(80, 20, 11, Paint.Beetle), Dot(24, 90, 11, Paint.Petal), Dot(78, 90, 11, Paint.Bird)];
    }

    private static IEnumerable<Line> Bird(double x, double y, double size) =>
    [
        .. Circle(x, y, 8 * size, 9, 3.6, Paint.Bird), Straight(x + 9 * size, y, x + 17 * size, y + 1.5, 4.6, Paint.Hero), Dot(x + 2, y - 2, 3.4, Paint.Bird),
    ];

    /// <summary>A ladybird on the slope of the roof.</summary>
    private static IEnumerable<Line> Beetle(double x, double y, double slope)
    {
        Line[] lines =
        [
            Straight(-2.6, -2.6, 2.2, -2.6, 9, Paint.Beetle), Dot(7.6, -1.6, 4.6), Straight(8.6, -3.4, 10.6, -6.4, 1.6),
            Dot(-4, -3, 2.8, Paint.Hero), Dot(.4, -4.6, 2.8, Paint.Hero), Dot(2, -.8, 2.4, Paint.Hero),
        ];
        Point Turn(Point p) => new(x + p.X * Cos(slope) - p.Y * Sin(slope), y + p.X * Sin(slope) + p.Y * Cos(slope));
        return lines.Select(line => line with { From = Turn(line.From), Over = Turn(line.Over), To = Turn(line.To) });
    }

    private static IEnumerable<Line> Bee(double x, double y, double wing) =>
    [
        Straight(x - 3.8, y, x + 3.8, y, 6.2, Paint.Hero), Straight(x - 1, y - 2.3, x - 1, y + 2.3, 1.7, Paint.Petal), Straight(x + 2.5, y - 2.1, x + 2.5, y + 2.1, 1.7, Paint.Petal),
        Straight(x - 1, y - 3.8, x - 4.8, y - 7.6 - 1.9 * wing, 2.5), Straight(x + 1, y - 3.8, x + 3.8, y - 7.6 - 1.9 * wing, 2.5),
    ];

    private static IEnumerable<Line> Flower(double x, double y, double radius, int petals, double width, Paint paint, double turn) =>
    [
        .. Enumerable.Range(0, petals).Select(i => Tau * i / petals + turn)
            .Select(a => Straight(x + radius * .38 * Sin(a), y - radius * .38 * Cos(a), x + radius * Sin(a), y - radius * Cos(a), width, paint)),
        Dot(x, y, radius * .62, Paint.Hero),
    ];

    private static IEnumerable<Line> Circle(double x, double y, double radius, int parts, double width, Paint paint)
    {
        var half = PI / parts * .62;
        Point At(double a, double r) => new(x + r * Sin(a), y - r * Cos(a));
        return Enumerable.Range(0, parts).Select(i => Tau * i / parts).Select(a => new Line(At(a - half, radius), At(a, radius / Cos(half)), At(a + half, radius), width, paint));
    }

    private static Line Straight(double x, double y, double toX, double toY, double width, Paint paint = Paint.House) =>
        new(new(x, y), new((x + toX) / 2, (y + toY) / 2), new(toX, toY), width, paint);

    private static Line Dot(double x, double y, double width, Paint paint = Paint.House) => Straight(x, y, x + .01, y, width, paint);

    private static double Mix(double a, double b, double t) => a + (b - a) * t;
}

/// <summary>The birdhouse in a window. Under the mouse the bird looks out, the ladybird walks and the bee flies. During a download everybody is busy too: the house is pale and gets its colors from the ground up.</summary>
internal sealed class BirdhouseSign : RayView
{
    private const double OpenSeconds = .65;
    private const double Pale = .25;
    private double progress, seconds, last, load, shown;
    private bool hovered;
    private double? share;

    /// <summary>How much of a file is here, from 0 to 1. Null: nothing is being downloaded.</summary>
    internal double? Share
    {
        get => share;
        set
        {
            if (!Moving(Now)) last = Now;
            if (share == null && value != null && load == 0) shown = value.Value;
            share = value;
            Refresh();
        }
    }
    private bool Busy => hovered || share != null;

    public BirdhouseSign()
    {
        MouseEnter += (_, _) => Hover(true);
        MouseLeave += (_, _) => Hover(false);
    }

    internal void Hover(bool on)
    {
        if (!Moving(Now)) last = Now;
        hovered = on;
        Refresh();
    }

    protected override void OnConnected() => last = Now;
    protected override void OnDisconnected() => hovered = false;
    protected override void Reset() => progress = seconds = load = 0;

    protected override void UpdateFrame(double now)
    {
        // Without animation only the picture at rest is shown.
        if (!Animations.Allowed)
        {
            Reset();
            (load, shown) = share is { } there ? (1, there) : (0, 0);
            return;
        }
        var passed = Clamp(now - last, 0, .05); // A late frame must not make the guests jump.
        last = now;
        progress = Clamp(progress + (Busy ? passed : -passed) / OpenSeconds, 0, 1);
        load = Clamp(load + (share != null ? passed : -passed) / OpenSeconds, 0, 1);
        if (share is { } goal) shown += (goal - shown) * (1 - Exp(-9 * passed));
        seconds = progress > 0 ? seconds + passed : 0;
    }

    protected override bool Moving(double now) => Animations.Allowed && (Busy || progress > 0);

    protected override void OnRender(DrawingContext canvas)
    {
        base.OnRender(canvas);
        var box = new Rect(RenderSize);
        canvas.DrawRectangle(Brushes.Transparent, null, box);
        if (Theme.Current is not { } theme) return;
        if (load > 0) canvas.PushOpacity(1 - (1 - Pale) * load);
        House();
        if (load <= 0) return;
        canvas.Pop();
        canvas.PushClip(new RectangleGeometry(new Rect(0, box.Height * (1 - shown), box.Width, box.Height * shown)));
        House();
        canvas.Pop();

        void House() => Birdhouse.Draw(canvas, box, Min(box.Width, box.Height), SceneLayer.PaletteOf(this), theme.Dark, theme.Contrast,
            progress * progress * (3 - 2 * progress), seconds);
    }
}
