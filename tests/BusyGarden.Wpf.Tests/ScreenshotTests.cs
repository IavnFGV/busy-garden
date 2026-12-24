using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BusyGarden.Support;
using BusyGarden.Wpf.Pages;
using Xunit;

namespace BusyGarden.Wpf.Tests;

public class ScreenshotTests
{
    // Noise does not compress: as PNG it would never fit the limit of the hub.
    [Fact]
    public void LargePictureBecomesSmaller() => Ui.Run(() =>
    {
        var large = Screenshot.FromBytes(Noise());
        Assert.True(large.Picture.PixelWidth <= 2560 && large.Data.Length <= Feedback.MaxPicture);
        Assert.Equal("jpg", Feedback.PictureType(large.Data));
    });

    [Fact]
    public void PhotoStandsUprightAndLosesItsNotes() => Ui.Run(() =>
    {
        var notes = new BitmapMetadata("jpg");
        notes.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);
        notes.SetQuery("/app1/ifd/{ushort=271}", "SECRET-CAMERA");
        var pixels = new byte[40 * 20 * 4];
        for (var y = 0; y < 20; y++) for (var x = 0; x < 20; x++) pixels[(y * 40 + x) * 4 + 2] = 255; // The left half is red.
        var bytes = Encode(new JpegBitmapEncoder { QualityLevel = 100 }, BitmapFrame.Create(BitmapSource.Create(40, 20, 96, 96, PixelFormats.Bgr32, null, pixels, 160), null, notes, null));
        Assert.True(bytes.AsSpan().IndexOf("SECRET-CAMERA"u8) >= 0);

        var photo = Screenshot.FromBytes(bytes);
        Assert.True(photo.Data.AsSpan().IndexOf("SECRET-CAMERA"u8) < 0);
        Assert.Equal((20, 40), (photo.Picture.PixelWidth, photo.Picture.PixelHeight));
        var top = new byte[4];
        photo.Picture.CopyPixels(new Int32Rect(10, 5, 1, 1), top, 4, 0);
        Assert.True(top[2] >= 200);
    });

    [Fact]
    public void SixthPictureIsRefusedAndAPictureAloneCanBeSent() => Ui.Run(() =>
    {
        var file = Path.Combine(Path.GetTempPath(), $"busy-garden-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(file, Encode(new PngBitmapEncoder(), BitmapFrame.Create(BitmapSource.Create(4, 4, 96, 96, PixelFormats.Bgr32, null, new byte[64], 16))));
        try
        {
            var app = new AppInfo("sample", "example/sample", "Sample", Path.GetTempPath(), new BuildVersion(1, 0, 0, 5), null);
            var page = new FeedbackPage();
            page.Connect(new Feedback(app, new Journal(app)), "");
            Assert.False(page.SendButton.IsEnabled);
            page.Attach([file]);
            Assert.True(page.SendButton.IsEnabled);
            page.Attach(Enumerable.Repeat(file, 5));
            Assert.Equal(Feedback.MaxPictures, page.PictureList.Children.Count);
            Assert.Equal(Visibility.Visible, page.Notice.Visibility);
        }
        finally { File.Delete(file); }
    });

    private static byte[] Noise()
    {
        var noise = new byte[3000 * 1500 * 4];
        new Random(1).NextBytes(noise);
        return Encode(new PngBitmapEncoder(), BitmapFrame.Create(BitmapSource.Create(3000, 1500, 96, 96, PixelFormats.Bgr32, null, noise, 3000 * 4)));
    }

    private static byte[] Encode(BitmapEncoder encoder, BitmapFrame frame)
    {
        encoder.Frames.Add(frame);
        using var memory = new MemoryStream();
        encoder.Save(memory);
        return memory.ToArray();
    }
}
