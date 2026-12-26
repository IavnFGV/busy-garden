using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BusyGarden.Wpf;
using Xunit;

namespace BusyGarden.Wpf.Tests;

public sealed class InstallWindowTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "garden window " + Guid.NewGuid());
    private string Progress => Path.Combine(folder, "progress.txt");
    private string Receipt => Path.Combine(folder, "receipt.txt");

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    [Theory]
    [InlineData("away")] // The new version is open.
    [InlineData("failed")] // The installer has failed and nobody opened the program.
    public async Task StaysWhileTheInstallerWorks(string end) => await Ui.Run(async () =>
    {
        var before = Shells();
        var page = new Grid();
        var owner = Ui.Hidden(new Window { Width = 400, Height = 300, Content = page });
        await Prepared(page, async window =>
        {
            await File.WriteAllLinesAsync(Receipt, ["v1.0.0-build.0002", "Pending", $"{Environment.ProcessId}"]);
            await window.ShowAsync();
        });
        owner.Close();
        using var shell = Assert.Single(Shells(), one => before.All(old => old.Id != one.Id));
        await Task.Delay(1500);
        shell.Refresh();
        Assert.False(shell.HasExited);
        Assert.Equal("Ставим обновление", shell.MainWindowTitle);
        await File.WriteAllTextAsync(Progress, "64");
        await Title("Ставим обновление, 64 %");
        await File.WriteAllTextAsync(Progress, ""); // The installer is just writing.
        await Task.Delay(400);
        await File.WriteAllTextAsync(Progress, "100");
        await Title("Ставим обновление, 100 %");
        Assert.False(shell.HasExited); // The program is not open yet.
        Assert.Empty(Directory.GetFiles(folder, "*.png"));
        Assert.Equal(["window.json", "window.ps1"], Directory.GetFiles(folder).Select(Path.GetFileName).Where(name => name!.StartsWith("window")).Order()); // The pictures are in its memory.
        async Task Title(string words)
        {
            for (var i = 0; i < 40; i++, await Task.Delay(100), shell.Refresh()) if (shell.MainWindowTitle == words) return;
            Assert.Equal(words, shell.MainWindowTitle);
        }
        if (end == "away") File.Delete(Receipt);
        else await File.WriteAllLinesAsync(Receipt, ["v1.0.0-build.0002", "Install", "1"]);
        await shell.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
    });

    [Fact]
    public async Task ChangedMindIsNotShown() => await Ui.Run(async () =>
    {
        var before = Shells();
        Process? shell = null;
        await Prepared(new Grid(), _ =>
        {
            shell = Assert.Single(Shells(), one => before.All(old => old.Id != one.Id));
            return Task.CompletedTask;
        });
        await shell!.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
    });

    [Fact]
    public async Task FramesShowTheMovieAndAProgramWithoutOneHasItsFlower() => await Ui.Run(async () =>
    {
        var seen = new List<double>();
        void Draw(DrawingContext canvas, Rect box, double share)
        {
            seen.Add(share);
            canvas.DrawRectangle(Brushes.Red, null, new Rect(0, 0, box.Width * share, box.Height));
        }
        var sheet = await InstallWindow.Sheet(Draw, null, 11, 20);
        Assert.Equal((200, 40), (sheet.PixelWidth, sheet.PixelHeight));
        Assert.Equal(Enumerable.Range(0, 11).Select(i => i / 10.0), seen); // To the very end.
        Assert.Equal((false, true), (Drawn(sheet, 0, 0), Drawn(sheet, 0, 1)));
        seen.Clear();
        await InstallWindow.Sheet(Draw, null, 4, 20, circle: true);
        Assert.Equal([0, .25, .5, .75], seen);
        seen.Clear();
        await InstallWindow.Sheet(Draw, null, 1, 20);
        Assert.Equal([1], seen);
        Assert.Equal((720, 220), (InstallWindow.Numbers(1).PixelWidth, InstallWindow.Numbers(1).PixelHeight));
        Assert.True(Drawn(await InstallWindow.Sheet(null, null, 1, 100), 0, 0, 100));
    });

    private static InstallMovie Movie => new((canvas, box, share) => canvas.DrawRectangle(Brushes.Red, null, new Rect(0, 0, box.Width * share, box.Height)));

    private static bool Drawn(BitmapSource sheet, int column, int row, int side = 20)
    {
        var bytes = new byte[side * side * 4];
        sheet.CopyPixels(new Int32Rect(column * side, row * side, side, side), bytes, side * 4, 0);
        return bytes.Any(value => value != 0);
    }

    private async Task Prepared(FrameworkElement page, Func<InstallWindow, Task> use)
    {
        using var window = await InstallWindow.PrepareAsync(page, Movie, folder, Receipt, Progress, Path.Combine(folder, "app", "Nobody.exe"));
        await use(window);
    }

    private static Process[] Shells() => Process.GetProcessesByName("powershell");
}
