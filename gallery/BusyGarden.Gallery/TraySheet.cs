using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Colors = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Gallery;

/// <summary>The icon near the clock on a light or a dark taskbar: every point of it, eight times as large, and in its own size. On the right a simpler small drawing, a proposal for the author.</summary>
internal sealed class TraySheet(Flower flower, bool dark) : FrameworkElement
{
    private const int Zoom = 8;
    private const double Points = 1.5; // Of a picture of Shots in one unit of the window.
    private const double Sleepy = .5; // The lid of the proposal: lower than in the large flower, or it looks almost open in 16 points.
    private static readonly int[] Sizes = [16, 20, 24, 32];

    protected override Size MeasureOverride(Size available) => new(1060, 64 + Sizes.Sum(size => size * Zoom / Points + 24));

    protected override void OnRender(DrawingContext canvas)
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        canvas.DrawRectangle(new SolidColorBrush(dark ? Color.FromRgb(0x1C, 0x1C, 0x1C) : Color.FromRgb(0xEE, 0xEE, 0xEE)), null, new Rect(RenderSize));
        var ink = dark ? Brushes.White : Brushes.Black;
        void Say(string text, double x, double y) => canvas.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, ink, 1), new Point(x, y));
        var pair = Colors.Current.Pair(flower.Pair!);
        var (first, second) = dark ? (pair.Icon.First, pair.Icon.Second) : pair.Sign(dark: false);
        var colors = new EyePainter.Colors(Theme.Color(first), Theme.Color(second), Theme.Color(dark ? flower.HeroColor!.Icon : flower.HeroColor!.Light), Theme.Color(first), Theme.Color(flower.Eye!.Ink));
        var (now, simple) = (Eye.Of(flower)!, Eye.Of(Simpler(flower))!);
        var columns = new (string Name, Eye Eye, EyePose Pose)[]
        {
            (Speech.Text("clock.open"), now, EyePose.Calm), (Speech.Text("clock.dozes"), now, now.Drowsy),
            (Speech.Text("clock.open"), simple, EyePose.Calm), (Speech.Text("clock.dozes"), simple, new(Sleepy)),
        };
        Say(Speech.Text("clock.now"), 50, 10);
        Say(Speech.Text("clock.proposal"), 50 + 2 * 250, 10);

        var y = 60.0;
        foreach (var size in Sizes)
        {
            Say(size.ToString(), 12, y);
            foreach (var (column, i) in columns.Select((column, i) => (column, i)))
            {
                var x = 50.0 + i * 250;
                if (size == Sizes[0]) Say(column.Name, x, 32);
                if (i > 1 && size > 20) continue;
                var picture = Decoded(IconPicture.Png((at, side) => EyePainter.Draw(at, new Rect(0, 0, side, side), column.Eye.Draw(column.Pose, side), colors), size));
                canvas.DrawImage(picture, new Rect(x, y, size * Zoom / Points, size * Zoom / Points));
                canvas.DrawImage(picture, new Rect(x + size * Zoom / Points + 12, y, size / Points, size / Points));
            }
            y += size * Zoom / Points + 24;
        }
    }

    // Five round petals with the notch above, a large eye. The large flower stays as it is.
    private static Flower Simpler(Flower flower)
    {
        double[] On(double degrees, double radius) => [8 + radius * Math.Cos(degrees * Math.PI / 180), 8.2 + radius * Math.Sin(degrees * Math.PI / 180)];
        var petals = Enumerable.Range(0, 5).SelectMany(i =>
        {
            var tip = 90 + i * 72;
            return new RayLine[] { new() { Points = [On(tip - 36, 4.9), On(tip - 32, 8.4), On(tip, 7.5)] }, new() { Points = [On(tip, 7.5), On(tip + 32, 8.4), On(tip + 36, 4.9)] } };
        });
        var hero = flower.Icons[0].Lines.Single(line => line.Hero);
        return flower with
        {
            Icons = [flower.Icons[0] with { UpTo = 20, Width = 1.2, Lines = [.. petals, hero] }, .. flower.Icons.Skip(1)],
            Eye = flower.Eye! with { Sizes = [flower.Eye.Sizes[0] with { UpTo = 20, Y = 2, Spot = 31, Pupil = 11, Half = 36, Top = 34, Width = 12 }, .. flower.Eye.Sizes.Skip(1)] },
        };
    }

    private static BitmapSource Decoded(byte[] png)
    {
        using var file = new MemoryStream(png);
        return BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }
}
