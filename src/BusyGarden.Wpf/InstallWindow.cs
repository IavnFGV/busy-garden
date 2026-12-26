using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>What the program draws while its update is being installed. It is drawn beforehand, because then the program is closed.</summary>
/// <param name="Draw">The canvas, the square to draw in and how much is installed, from 0 to 1. It follows the installer; when that says nothing, it goes there and back.</param>
public sealed record InstallMovie(Action<DrawingContext, Rect, double> Draw)
{
    /// <summary>All files are in their places, but the program is not open yet: goes round, the moment is from 0 to 1. It begins and ends like Draw at 1. Without it the picture waits.</summary>
    public Action<DrawingContext, Rect, double>? Ready { get; init; }
}

/// <summary>
/// A small window that lives while the files of the program are being replaced. Windows' own PowerShell shows it: nothing of the program may be open then.
/// It is only a picture of the work: when it cannot be shown, the update goes on without it.
/// </summary>
internal sealed class InstallWindow : IDisposable
{
    private const double Side = 144, Edge = 24, Corner = 14;
    private const int Columns = 10, Frames = 100;
    private const double Round = 4; // Seconds for all frames.
    private static readonly Size Label = new(72, 20);
    private static readonly TimeSpan Start = TimeSpan.FromSeconds(20), Answer = TimeSpan.FromSeconds(5); // A cold PowerShell on a busy computer is slow.
    private readonly Process process;

    private InstallWindow(Process process) => this.process = process;

    /// <summary>Draws everything and starts the window, which is not seen yet.</summary>
    /// <param name="page">Where the button is: the window will stand in the middle of its window.</param>
    /// <param name="receipt">Lies there while the installation goes on, see UpdateInstall.</param>
    /// <param name="progress">The installer writes there how much is done.</param>
    /// <param name="folder">Outside of the folder of the program.</param>
    internal static async Task<InstallWindow> PrepareAsync(FrameworkElement page, InstallMovie? movie, string folder, string receipt, string progress, string exe)
    {
        Directory.CreateDirectory(folder);
        var owner = Window.GetWindow(page);
        var scale = VisualTreeHelper.GetDpi(page).DpiScaleX;
        var card = Card(out var place, out var number);
        // Without animation there is only the picture of the end, and the numbers go on.
        var frames = Animations.Allowed && movie != null ? Frames : 1;
        var round = frames > 1 ? movie!.Ready : null;
        var pixels = (int)Math.Ceiling(Side * scale);
        var sheet = await Sheet(movie?.Draw, RayView.GetFlower(page), frames, pixels);
        await Task.WhenAll(Write("card.png", Png(Picture(card, card.RenderSize, scale))), Write("frames.png", Png(sheet)), Write("numbers.png", Png(Numbers(scale))));
        if (round != null) await Write("ready.png", Png(await Sheet(round, null, Frames, pixels, circle: true)));

        var middle = Middle(owner, scale);
        await Write("window.json", JsonSerializer.SerializeToUtf8Bytes(new
        {
            title = Speech.Text("garden.update.installing"), width = card.RenderSize.Width, height = card.RenderSize.Height, side = Side, left = place.X, top = place.Y,
            frames, ready = round != null, columns = Columns, pixels, seconds = Round,
            labelWidth = Label.Width, labelHeight = Label.Height, labelLeft = number.X, labelTop = number.Y,
            x = middle?.X - card.RenderSize.Width / 2, y = middle?.Y - card.RenderSize.Height / 2,
            receipt, progress, exe, process = Path.GetFileNameWithoutExtension(exe), silent = 5, opening = 4, patience = 10, most = 900,
        }));
        using (var script = typeof(InstallWindow).Assembly.GetManifestResourceStream("install-window.ps1")!)
        using (var file = File.Create(Path.Combine(folder, "window.ps1"))) await script.CopyToAsync(file);

        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, WorkingDirectory = folder,
        };
        foreach (var word in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-STA", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(folder, "window.ps1") }) start.ArgumentList.Add(word);
        start.Environment["GARDEN_INSTALL_WINDOW"] = folder;
        var window = new InstallWindow(Process.Start(start) ?? throw new IOException("PowerShell"));
        try { await window.Hear("READY", Start); }
        catch
        {
            window.Dispose();
            throw;
        }
        return window;

        Task Write(string name, byte[] bytes) => File.WriteAllBytesAsync(Path.Combine(folder, name), bytes);
    }

    /// <summary>From now on it is seen and closes by itself: when the program has opened again, or when nobody works any more.</summary>
    internal async Task ShowAsync()
    {
        await process.StandardInput.WriteLineAsync("SHOW");
        await process.StandardInput.FlushAsync();
        await Hear("SHOWN", Answer);
    }

    private async Task Hear(string word, TimeSpan patience)
    {
        var answer = await process.StandardOutput.ReadLineAsync().WaitAsync(patience);
        if (answer != word) throw new IOException("InstallWindow");
    }

    /// <summary>One that has not been shown goes away, a shown one stays.</summary>
    public void Dispose()
    {
        try { process.StandardInput.Close(); }
        catch (IOException) { }
        process.Dispose();
    }

    /// <summary>The window as a picture, with empty places for the movie and for the number.</summary>
    internal static FrameworkElement Card(out Point place, out Point number)
    {
        var words = new TextBlock { Text = Speech.Text("garden.update.installing"), TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
        words.SetResourceReference(FrameworkElement.StyleProperty, "BodyText");
        words.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        words.SetResourceReference(TextBlock.FontFamilyProperty, "TextFont");
        var room = new Border { Width = Side, Height = Side };
        var share = new Border { Width = Label.Width, Height = Label.Height, Margin = new Thickness(0, 2, 0, 0) };
        var card = new Border
        {
            CornerRadius = new CornerRadius(Corner), BorderThickness = new Thickness(1), Padding = new Thickness(Edge, Edge, Edge, Edge - 4), MinWidth = Side + 4 * Edge,
            Child = new StackPanel { Children = { room, words, share } },
        };
        card.SetResourceReference(Border.BackgroundProperty, "Raised");
        card.SetResourceReference(Border.BorderBrushProperty, "Line");
        card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        card.Arrange(new Rect(card.DesiredSize));
        card.UpdateLayout();
        (place, number) = (room.TranslatePoint(new Point(), card), share.TranslatePoint(new Point(), card));
        return card;
    }

    /// <summary>«0 %» to «100 %», in rows: PowerShell does not have the font.</summary>
    internal static BitmapSource Numbers(double scale)
    {
        var all = new UniformGrid { Columns = Columns };
        for (var i = 0; i <= 100; i++)
        {
            var text = new TextBlock { Text = Speech.Text("garden.update.share", i), Width = Label.Width, Height = Label.Height, TextAlignment = TextAlignment.Center };
            text.SetResourceReference(FrameworkElement.StyleProperty, "NoteText");
            text.SetResourceReference(TextBlock.FontFamilyProperty, "TextFont");
            Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
            all.Children.Add(text);
        }
        all.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        all.Arrange(new Rect(all.DesiredSize));
        all.UpdateLayout();
        return Picture(all, all.RenderSize, scale);
    }

    /// <summary>All frames in one picture, in rows. Without a movie of the program its flower stands still.</summary>
    /// <param name="circle">The end is the beginning, so it is not drawn twice.</param>
    internal static async Task<BitmapSource> Sheet(Action<DrawingContext, Rect, double>? movie, Flower? flower, int frames, int pixels, bool circle = false)
    {
        var sheet = new RenderTargetBitmap(Math.Min(frames, Columns) * pixels, (frames + Columns - 1) / Columns * pixels, 96, 96, PixelFormats.Pbgra32);
        for (var i = 0; i < frames; i++)
        {
            var corner = new Point(i % Columns * pixels, i / Columns * pixels);
            var drawing = new DrawingVisual();
            using (var canvas = drawing.RenderOpen())
            {
                canvas.PushClip(new RectangleGeometry(new Rect(corner, new Size(pixels, pixels))));
                canvas.PushTransform(new TranslateTransform(corner.X, corner.Y));
                canvas.PushTransform(new ScaleTransform(pixels / Side, pixels / Side)); // The program draws in units of the window.
                var box = new Rect(0, 0, Side, Side);
                if (movie != null) movie(canvas, box, frames == 1 ? 1 : (double)i / (circle ? frames : frames - 1));
                else canvas.DrawImage(Calm(flower, pixels), box);
            }
            sheet.Render(drawing);
            if (i % 5 == 4) await Dispatcher.Yield(DispatcherPriority.Background); // The window of the program stays alive meanwhile.
        }
        sheet.Freeze();
        return sheet;
    }

    private static BitmapSource Calm(Flower? flower, int pixels)
    {
        var sign = new FlowerSign { Width = Side, Height = Side };
        if (flower != null) RayView.SetFlower(sign, flower);
        sign.Measure(new Size(Side, Side));
        sign.Arrange(new Rect(0, 0, Side, Side));
        sign.UpdateLayout();
        return Picture(sign, new Size(Side, Side), pixels / Side);
    }

    private static BitmapSource Picture(Visual visual, Size size, double scale)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static byte[] Png(BitmapSource picture)
    {
        using var file = new MemoryStream();
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(file);
        return file.ToArray();
    }

    /// <summary>Null: the middle of the screen. PowerShell counts in the scale of the main screen, on another scale its place would be wrong.</summary>
    private static Point? Middle(Window? owner, double scale)
    {
        if (owner is not { IsVisible: true } || owner.WindowState == WindowState.Minimized || Math.Abs(GetDpiForSystem() / 96.0 - scale) > .01) return null;
        var pixels = owner.PointToScreen(new Point(owner.ActualWidth / 2, owner.ActualHeight / 2));
        return new(pixels.X / scale, pixels.Y / scale);
    }

    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
}
