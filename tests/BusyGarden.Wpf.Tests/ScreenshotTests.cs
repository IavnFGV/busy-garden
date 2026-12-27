using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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

    [Fact]
    public Task PictureIsPastedWhereverTheKeyboardIs() => Ui.Run(async () =>
    {
        var app = new AppInfo("sample", "example/sample", "Sample", Path.GetTempPath(), new BuildVersion(1, 0, 0, 5), null);
        var picture = Encode(new PngBitmapEncoder(), BitmapFrame.Create(BitmapSource.Create(4, 4, 96, 96, PixelFormats.Bgr32, null, new byte[64], 16)));
        var page = new FeedbackPage { Offered = () => true, Taken = () => [() => Screenshot.FromBytes(picture)] };
        page.Connect(new Feedback(app, new Journal(app)), "");
        var (other, sections) = (new TextBox(), new ListBox());
        var window = Ui.Hidden(new BusyGardenWindow { Width = 700, Height = 600, Content = new StackPanel { Children = { sections, other, page } } });
        await Ui.Settle();

        Assert.True(page.PasteHere(sections) && page.PasteHere(null));
        Assert.True(ApplicationCommands.Paste.CanExecute(null, page.MessageBox)); // The same as the menu of the field.
        ApplicationCommands.Paste.Execute(null, page.MessageBox);
        Assert.Equal((3, ""), (page.PictureList.Children.Count, page.MessageBox.Text));
        Assert.False(page.PasteHere(other)); // Another field of the window takes its own.
        page.Offered = () => false; // Only text there: it goes into the field as always.
        Assert.False(page.PasteHere(page.MessageBox));
        page.Offered = () => true;
        page.Visibility = Visibility.Collapsed;
        Assert.False(page.PasteHere(sections));
        Assert.Equal(3, page.PictureList.Children.Count);
        window.Close();
    });

    [Theory]
    [InlineData(Key.V, ModifierKeys.Control, true)]
    [InlineData(Key.Insert, ModifierKeys.Shift, true)]
    [InlineData(Key.V, ModifierKeys.Control | ModifierKeys.Shift, false)]
    [InlineData(Key.V, ModifierKeys.None, false)]
    public void PasteHasTwoKeys(Key key, ModifierKeys with, bool paste) => Assert.Equal(paste, FeedbackPage.IsPaste(key, with));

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
