using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;

namespace BusyGarden.Gallery;

public partial class ElementsPage : UserControl
{
    public ElementsPage()
    {
        InitializeComponent();
        BareSign.Content = new FlowerSign();
    }

    private void OpenMenu(object sender, RoutedEventArgs e) => Fill(ContextMenus.ForButton(MenuButton)).IsOpen = true;

    /// <summary>The window of an installation, for a few seconds and without an installation.</summary>
    private async void ShowInstall(object sender, RoutedEventArgs e)
    {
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

    /// <summary>An example of a movie: a flower goes down into the ground and comes up again. A program has one of its own.</summary>
    internal static InstallMovie Movie()
    {
        var (flower, painter) = (Flower.Get("daisy"), new RayPainter());
        var rays = RaySignShape.Of(flower, flower.RaysFor(104));
        var sign = (ColorOf("SignFirst"), ColorOf("SignSecond"), ColorOf("Hero"));
        var ground = new Pen(new SolidColorBrush(ColorOf("Line")), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        return new(TimeSpan.FromSeconds(Timings.Get("lap").Seconds), (canvas, box, moment) =>
        {
            var up = .5 + .5 * Math.Cos(Math.Tau * moment);
            var level = box.Bottom - 14;
            canvas.PushClip(new RectangleGeometry(new Rect(box.X, box.Y, box.Width, level - box.Y)));
            painter.Draw(canvas, new Rect(box.X + 20, box.Y + 8 + (1 - up) * 70, box.Width - 40, box.Width - 40), rays, sign);
            canvas.Pop();
            canvas.DrawLine(ground, new Point(box.X + 24, level), new Point(box.Right - 24, level));
        });

        Color ColorOf(string name) => ((SolidColorBrush)Application.Current.Resources[name]).Color;
    }

    internal static ContextMenu Fill(ContextMenu menu)
    {
        var more = new MenuItem { Header = Speech.Text("menu.more") };
        more.Items.Add(new MenuItem { Header = Speech.Text("menu.inner") });
        foreach (var item in new object[]
                 {
                     new MenuItem { Header = Speech.Text("menu.open"), InputGestureText = "Enter" },
                     new MenuItem { Header = Speech.Text("menu.copy"), InputGestureText = "Ctrl+C" },
                     new Separator(),
                     new MenuItem { Header = Speech.Text("menu.on-top"), IsCheckable = true, IsChecked = true },
                     new MenuItem { Header = Speech.Text("menu.disabled"), IsEnabled = false }, more,
                 }) menu.Items.Add(item);
        Sign.SetIcon((MenuItem)menu.Items[0], "open-file");
        Sign.SetIcon((MenuItem)menu.Items[1], "copy");
        return menu;
    }
}
