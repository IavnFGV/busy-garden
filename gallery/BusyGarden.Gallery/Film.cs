using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Colors = BusyGarden.Motion.Data.Colors;
using static System.Math;

namespace BusyGarden.Gallery;

/// <summary>
/// The moving picture of README: everybody at work at once. The engine is asked for each moment, so nothing is recorded from the screen.
/// It ends as it starts. scripts/film.py puts the frames together.
/// </summary>
internal static class Film
{
    internal const int Rate = 20; // A GIF counts in hundredths of a second, so 5 of them.
    private const double Width = 760, Height = 212, Scale = 1.5, House = 96, Bloom = 92, IconSize = 40;

    private static readonly (string Flower, int[] Turns, string[] Icons)[] Beds =
        [("daisy", [0, 1], ["settings", "write", "folder", "start"]), ("iris", [0, 2], ["copy", "view", "save", "update"])];

    private static double Turn => Timings.Get("header-life").Seconds;
    private static double Whole => Turn * Beds[0].Turns.Length;

    /// <param name="part">A frame takes a third of a second, so several copies of the program share them.</param>
    internal static void Make(string folder, int part, int parts)
    {
        foreach (var dark in new[] { false, true })
        {
            var place = Directory.CreateDirectory(Path.Combine(folder, dark ? "dark" : "light")).FullName;
            for (var i = part; i < (int)Round(Whole * Rate); i += parts) Save(i / (double)Rate, dark, Path.Combine(place, $"{i:000}.png"));
        }
    }

    private static void Save(double now, bool dark, string file)
    {
        var picture = new DrawingVisual();
        using (var canvas = picture.RenderOpen()) Draw(canvas, now, dark);
        var bitmap = new RenderTargetBitmap((int)(Width * Scale), (int)(Height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        using var stream = File.Create(file);
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } }.Save(stream);
    }

    private static void Draw(DrawingContext canvas, double now, bool dark)
    {
        var common = dark ? Colors.Current.Themes.Dark : Colors.Current.Themes.Light;
        var surface = Theme.Color(common.Surface);
        var ink = Theme.Color(common.Ink);
        canvas.DrawRectangle(new SolidColorBrush(Color.FromRgb(surface.R, surface.G, surface.B)), null, new Rect(0, 0, Width, Height));

        var hover = Timings.Get("hover").Seconds;
        var (first, second) = Colors.Current.Pair("sea").Sign(dark);
        Birdhouse.Draw(canvas, new Rect(24, 20, House, House), House, (Theme.Color(first), Theme.Color(second), Theme.Color(second)), dark, false,
            MotionEase.At("hover", Clamp(Min(now, Whole - now) / hover, 0, 1)), now);
        Name(canvas, now, hover, ink);

        var painter = new RayPainter();
        for (var bed = 0; bed < Beds.Length; bed++)
        {
            var (id, turns, icons) = Beds[bed];
            var flower = Flower.Get(id);
            var pair = Colors.Current.Pair(flower.Pair ?? (Colors.Current.Pairs.Any(own => own.Id == id) ? id : "sea"));
            var (from, to) = pair.Sign(dark);
            var palette = (Theme.Color(from), Theme.Color(to), Theme.Color(flower.HeroColor?.In(dark) ?? pair.In(dark).Accent));

            var turn = FlowerLife.Of(flower).SignTurns[turns[Min((int)(now / Turn), turns.Length - 1)]];
            var box = new Rect(540 + bed * 104, 22, Bloom, Bloom);
            box.Inflate(-Bloom * .12, -Bloom * .12);
            painter.Draw(canvas, box, turn(flower, flower.RaysFor(Bloom), now % Turn), palette);

            for (var i = 0; i < icons.Length; i++)
            {
                var at = bed * icons.Length + i;
                var frame = Icon(flower, icons[i], (now + at * hover) % Turn);
                painter.Draw(canvas, new Rect(38 + at * 92, 148, IconSize, IconSize), frame, palette, ink, thinnest: 1.5, finest: RayPainter.Finest(frame.Length));
            }
        }
    }

    /// <summary>One round of an icon under the mouse. It is a little shorter than the turn of a flower, the rest of the time the icon stands.</summary>
    private static RayStroke[] Icon(Flower flower, string id, double seconds)
    {
        var round = Timings.Get("hover").Seconds * 2 + Timings.Get("lap").Seconds + Timings.Get("shake").Seconds + Timings.Get("hover-rest").Seconds;
        var motion = new MenuHoverMotion(flower, Icons.Get(id), RayMotion.Current);
        motion.Hover(true, 0);
        return motion.Frame(Min(seconds, round - .01));
    }

    /// <summary>The name hides in the house and comes out in the other language, then the same way back.</summary>
    private static void Name(DrawingContext canvas, double now, double hover, Color ink)
    {
        var second = now >= Turn / 2 && now < Turn * 1.5;
        var near = Min(Abs(now - Turn / 2), Abs(now - Turn * 1.5)); // From the moment when the languages change.
        var way = MotionEase.At("hover", Clamp(near / hover, 0, 1));
        var mark = TypeScale.Current.Wordmark;
        var words = new FormattedText(BirdhouseName.Names[second ? 1 : 0], CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(BusyGarden.Wpf.Fonts.Name, FontStyles.Normal, BusyGarden.Wpf.Fonts.Weight(mark.Weight), FontStretches.Normal), House * mark.Size / mark.Sign, new SolidColorBrush(ink), Scale);
        const double left = 24 + House * 1.12;
        canvas.PushClip(new RectangleGeometry(new Rect(left, 0, Width - left, Height)));
        canvas.PushOpacity(way);
        canvas.DrawText(words, new Point(left - words.Width * (1 - way), 20 + (House - words.Height) / 2));
        canvas.Pop();
        canvas.Pop();
    }
}
