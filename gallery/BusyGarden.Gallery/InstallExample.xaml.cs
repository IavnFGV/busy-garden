using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BusyGarden.Wpf;

namespace BusyGarden.Gallery;

/// <summary>An example for the programs: what is seen while an update is being installed.</summary>
public partial class InstallExample : UserControl
{
    public InstallExample() => InitializeComponent();

    /// <summary>The window of an installation, for a few seconds and without an installation.</summary>
    internal async Task PlayAsync()
    {
        if (!InstallButton.IsEnabled) return;
        InstallButton.IsEnabled = false;
        var folder = Path.Combine(Invented.App.DataFolder, "window");
        var (receipt, progress) = (Path.Combine(folder, "receipt.txt"), Path.Combine(folder, "progress.txt"));
        try
        {
            using var window = await InstallWindow.PrepareAsync(this, Movie(), folder, receipt, progress, Environment.ProcessPath!);
            await File.WriteAllLinesAsync(receipt, ["v1.5.0-build.0013", "Pending", $"{Environment.ProcessId}"]);
            await window.ShowAsync();
            for (var share = 0; share <= 100; share += 2)
            {
                await File.WriteAllTextAsync(progress, $"{share}");
                await Task.Delay(120);
            }
            await Task.Delay(TimeSpan.FromSeconds(4)); // The new version is starting.
        }
        catch (Exception error) when (error is IOException or TimeoutException) { }
        finally
        {
            File.Delete(receipt);
            File.Delete(progress);
            InstallButton.IsEnabled = true;
        }
    }

    private void ShowInstall(object sender, RoutedEventArgs e) => _ = PlayAsync();

    /// <summary>An example for the programs: the birdhouse is the sign of this window itself. Each program makes a movie of its own sign.</summary>
    internal static InstallMovie Movie()
    {
        var (theme, colors) = (Theme.Current!, (ColorOf("SignFirst"), ColorOf("SignSecond"), ColorOf("Hero")));
        return new((canvas, box, share) => Birdhouse.Install(canvas, box, colors, theme.Dark, theme.Contrast, share))
        {
            // The house is ready, everybody in it is busy until the program opens.
            Ready = (canvas, box, moment) => Birdhouse.Draw(canvas, box, box.Width, colors, theme.Dark, theme.Contrast, Up(moment / .2) * Up((1 - moment) / .2), moment * 4),
        };

        static double Up(double t) => (t = Math.Clamp(t, 0, 1)) * t * (3 - 2 * t);

        Color ColorOf(string name) => ((SolidColorBrush)Application.Current.Resources[name]).Color;
    }
}
