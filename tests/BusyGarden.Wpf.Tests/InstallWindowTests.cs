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
        Assert.Equal(["window.json", "window.ps1"], Directory.GetFiles(folder).Select(Path.GetFileName).Where(name => name != "receipt.txt").Order()); // The pictures are in its memory.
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
        var movie = new InstallMovie(TimeSpan.FromSeconds(1), (canvas, box, moment) =>
        {
            seen.Add(moment);
            canvas.DrawRectangle(Brushes.Red, null, new Rect(0, 0, box.Width * moment, box.Height));
        }) { Still = .5 };
        var sheet = await InstallWindow.Sheet(movie, null, 12, 20);
        Assert.Equal((200, 40), (sheet.PixelWidth, sheet.PixelHeight));
        Assert.Equal(Enumerable.Range(0, 12).Select(i => i / 12.0), seen);
        Assert.Equal((false, true), (Drawn(sheet, 0, 0), Drawn(sheet, 1, 1))); // Nothing at the start, almost everything in the last frame.
        seen.Clear();
        await InstallWindow.Sheet(movie, null, 1, 20);
        Assert.Equal([.5], seen);
        Assert.True(Drawn(await InstallWindow.Sheet(null, null, 1, 100), 0, 0, 100));
    });

    private static bool Drawn(BitmapSource sheet, int column, int row, int side = 20)
    {
        var bytes = new byte[side * side * 4];
        sheet.CopyPixels(new Int32Rect(column * side, row * side, side, side), bytes, side * 4, 0);
        return bytes.Any(value => value != 0);
    }

    private async Task Prepared(FrameworkElement page, Func<InstallWindow, Task> use)
    {
        using var window = await InstallWindow.PrepareAsync(page, null, folder, Receipt, Path.Combine(folder, "app", "Nobody.exe"));
        await use(window);
    }

    private static Process[] Shells() => Process.GetProcessesByName("powershell");
}
