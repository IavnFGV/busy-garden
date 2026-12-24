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

/// <summary>The icon near the clock on a light or a dark taskbar: every point of it, eight times as large, and in its own size.</summary>
internal sealed class TraySheet(Flower flower, bool dark) : FrameworkElement
{
    private const int Zoom = 8;
    private const double Points = 1.5; // Of a picture of Shots in one unit of the window.
    private static readonly int[] Sizes = [16, 20, 24, 32];

    protected override Size MeasureOverride(Size available) => new(530, 64 + Sizes.Sum(size => size * Zoom / Points + 24));

    protected override void OnRender(DrawingContext canvas)
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        canvas.DrawRectangle(new SolidColorBrush(dark ? Color.FromRgb(0x1C, 0x1C, 0x1C) : Color.FromRgb(0xEE, 0xEE, 0xEE)), null, new Rect(RenderSize));
        var ink = dark ? Brushes.White : Brushes.Black;
        void Say(string text, double x, double y) => canvas.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, ink, 1), new Point(x, y));
        var pair = Colors.Current.Pair(flower.Pair!);
        var (first, second) = dark ? (pair.Icon.First, pair.Icon.Second) : pair.Sign(dark: false);
        var colors = new EyePainter.Colors(Theme.Color(first), Theme.Color(second), Theme.Color(dark ? flower.HeroColor!.Icon : flower.HeroColor!.Light), Theme.Color(first), Theme.Color(flower.Eye!.Ink));
        var eye = Eye.Of(flower)!;
        var columns = new (string Name, EyePose Pose)[] { (Speech.Text("clock.open"), EyePose.Calm), (Speech.Text("clock.dozes"), eye.Drowsy) };

        var y = 60.0;
        foreach (var size in Sizes)
        {
            Say(size.ToString(), 12, y);
            foreach (var (column, i) in columns.Select((column, i) => (column, i)))
            {
                var x = 50.0 + i * 250;
                if (size == Sizes[0]) Say(column.Name, x, 32);
                var picture = Decoded(IconPicture.Png((at, side) => EyePainter.Draw(at, new Rect(0, 0, side, side), eye.Draw(column.Pose, side), colors), size));
                canvas.DrawImage(picture, new Rect(x, y, size * Zoom / Points, size * Zoom / Points));
                canvas.DrawImage(picture, new Rect(x + size * Zoom / Points + 12, y, size / Points, size / Points));
            }
            y += size * Zoom / Points + 24;
        }
    }

    private static BitmapSource Decoded(byte[] png)
    {
        using var file = new MemoryStream(png);
        return BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }
}
