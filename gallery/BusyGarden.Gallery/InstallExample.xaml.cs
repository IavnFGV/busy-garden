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
        var receipt = Path.Combine(folder, "receipt.txt");
        try
        {
            using var window = await InstallWindow.PrepareAsync(this, Movie(), folder, receipt, Environment.ProcessPath!);
            await File.WriteAllLinesAsync(receipt, ["v1.5.0-build.0013", "Pending", $"{Environment.ProcessId}"]);
            await window.ShowAsync();
            await Task.Delay(TimeSpan.FromSeconds(6));
        }
        catch (Exception error) when (error is IOException or TimeoutException) { }
        finally
        {
            File.Delete(receipt);
            InstallButton.IsEnabled = true;
        }
    }

    private void ShowInstall(object sender, RoutedEventArgs e) => _ = PlayAsync();

    /// <summary>An example for the programs: the birdhouse is the sign of this window itself. Each program makes a movie of its own sign.</summary>
    internal static InstallMovie Movie()
    {
        var (theme, colors) = (Theme.Current!, (ColorOf("SignFirst"), ColorOf("SignSecond"), ColorOf("Hero")));
        return new(TimeSpan.FromSeconds(4), (canvas, box, moment) => Birdhouse.Install(canvas, box, colors, theme.Dark, theme.Contrast, moment)) { Still = .75 }; // Everybody is at home.

        Color ColorOf(string name) => ((SolidColorBrush)Application.Current.Resources[name]).Color;
    }
}
