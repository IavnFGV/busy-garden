using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Palisadnik.Wpf;

/// <summary>Draws the sign of the program in a square of this size, in pixels. The colors are in Theme.IconColors.</summary>
public delegate void DrawIcon(DrawingContext canvas, int size);

public static class IconPicture
{
    private static readonly int[] Sizes = [16, 20, 24, 32, 40, 48, 64, 256];

    /// <summary>For Window.Icon. All sizes in one: Windows takes a small one for the title and a large one for the taskbar.</summary>
    public static ImageSource ForWindow(DrawIcon draw)
    {
        var pictures = Sizes.Select(size => Png(draw, size)).ToArray();
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        foreach (var number in new[] { 0, 1, Sizes.Length }) writer.Write((ushort)number);
        var offset = 6 + 16 * Sizes.Length;
        foreach (var (size, picture) in Sizes.Zip(pictures))
        {
            writer.Write((byte)size); // 256 is written as 0.
            writer.Write((byte)size);
            foreach (var number in new[] { 0, 1, 32 }) writer.Write((ushort)number);
            writer.Write((uint)picture.Length);
            writer.Write((uint)offset);
            offset += picture.Length;
        }
        foreach (var picture in pictures) writer.Write(picture);
        writer.Flush();
        file.Position = 0;
        return BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }

    internal static byte[] Png(DrawIcon draw, int size)
    {
        var drawing = new DrawingVisual();
        using (var canvas = drawing.RenderOpen()) draw(canvas, size);
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
        using var buffer = new MemoryStream();
        encoder.Save(buffer);
        return buffer.ToArray();
    }
}
