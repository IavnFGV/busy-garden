using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using BusyGarden.Support;
using BusyGarden.Wpf.Pages;
using Xunit;

namespace BusyGarden.Wpf.Tests;

public class WindowTests
{
    private static readonly AppInfo App = new("sample", "example/sample", "Sample", Path.Combine(Path.GetTempPath(), "busy-garden-wpf-tests"), new BuildVersion(1, 0, 0, 5), null);

    [Fact]
    public void HeaderHoldsTheSignAndTheTitle() => Ui.Run(() =>
    {
        var sign = new Border();
        var window = Ui.Hidden(new BusyGardenWindow { Title = "Образец", Sign = sign, Width = 500, Height = 400 });
        Assert.Equal(34, sign.ActualWidth);
        Assert.Contains(Inside<TextBlock>(window), text => text.Text == "Образец");
        Assert.Contains("Onest", window.FontFamily.Source);
        window.Close();
    });

    [Fact]
    public async Task EscapeClosesOrHides() => await Ui.Run(async () =>
    {
        var window = Ui.Hidden(new BusyGardenWindow { HideOnClose = true });
        var closed = false;
        window.Closed += (_, _) => closed = true;
        Press(window, Key.Escape);
        await Ui.Settle();
        Assert.False(window.IsVisible);
        Assert.False(closed);
        window.CloseForGood();
        Assert.True(closed);
    });

    [Fact]
    public async Task WindowIsUnseenOnlyUntilItsFirstPicture() => await Ui.Run(async () =>
    {
        var ordinary = new Window { Width = 300, Height = 200 };
        WindowFrame.Follow(ordinary);
        foreach (var window in new[] { ordinary, new BusyGardenWindow { Width = 300, Height = 200 } })
        {
            Ui.Hidden(window);
            Assert.NotEqual(0, Cloaked(window));
            for (var i = 0; i < 50 && Cloaked(window) != 0; i++) await Task.Delay(20);
            Assert.Equal(0, Cloaked(window));
            window.Close();
        }
    });

    private static int Cloaked(Window window)
    {
        Assert.Equal(0, DwmGetWindowAttribute(new WindowInteropHelper(window).Handle, 14, out var value, sizeof(int)));
        return value;
    }

    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    [Theory]
    [InlineData(792, 592)]
    [InlineData(672, 492)]
    public async Task PagesFitAndHaveNoTinyText(double width, double height) => await Ui.Run(async () =>
    {
        var update = new UpdatePage();
        update.Connect(new UpdateSource(App, new UpdateChecker(App, new Answer("[]"))) { Daily = () => true });
        await update.CheckAsync();
        Assert.Equal("Доступных выпусков пока нет", update.StateText.Text);
        var feedback = new FeedbackPage();
        feedback.Connect(new Feedback(App, new Journal(App), new Answer("")), "Личного в журнале нет.");
        var about = new AboutPage();
        about.Connect(new AboutInfo("Образец с очень длинным названием", "Для проверки.", App.Version, "Легенда.") { Links = [("Код", new Uri("https://example.com"))] });

        foreach (var page in new UserControl[] { update, feedback, about })
        {
            var window = Ui.Hidden(new BusyGardenWindow { Width = width, Height = height, Content = new Grid { Margin = new Thickness(222, 18, 22, 18), Children = { page } } });
            await Ui.Settle();
            Assert.All(Inside<TextBlock>(page), text => Assert.True(text.FontSize >= 13, text.Text));
            Assert.All(Inside<Button>(page).Where(button => button.IsVisible), button =>
            {
                var place = button.TransformToAncestor(page).TransformBounds(new Rect(button.RenderSize));
                Assert.True(place.Right <= page.ActualWidth + .5, $"{button.Content} обрезана справа");
            });
            ((Grid)window.Content).Children.Clear();
            window.Close();
        }
    });

    [Fact]
    public async Task RescueHasBothWaysOut() => await Ui.Run(async () =>
    {
        var window = Ui.Hidden(new RescueWindow("Образец", new UpdateSource(App, new UpdateChecker(App, new Answer("[]"))), new Feedback(App, new Journal(App), new Answer("")), "Личного в журнале нет."));
        await Ui.Settle();
        Assert.Equal("Доступных выпусков пока нет", window.Update.StateText.Text); // It has looked by itself.
        Assert.Equal((true, false), (window.Update.IsVisible, window.Letter.IsVisible));
        window.ToLetter.IsChecked = true;
        Assert.Equal((false, true), (window.Update.IsVisible, window.Letter.IsVisible));
        window.Close();
    });

    [Fact]
    public async Task FailedCheckSaysSo() => await Ui.Run(async () =>
    {
        var page = new UpdatePage();
        page.Connect(new UpdateSource(App, new UpdateChecker(App, new Answer(null))));
        var told = 0;
        page.Checked += () => told++;
        await page.CheckAsync();
        Assert.Equal("Не удалось проверить обновления", page.StateText.Text);
        Assert.Equal(1, told);
        Assert.Equal(Visibility.Collapsed, page.DownloadButton.Visibility);
    });

    [Fact]
    public void DailyCheckIsChosenOnThePage() => Ui.Run(() =>
    {
        var (on, chosen) = (true, 0);
        var checker = new UpdateChecker(App, new Answer("[]"));
        var page = new UpdatePage();
        page.Connect(new UpdateSource(App, checker));
        Assert.Equal(Visibility.Collapsed, page.DailyBox.Visibility);
        page.Connect(new UpdateSource(App, checker) { Daily = () => on, DailyChosen = value => { on = value; chosen++; } });
        Assert.True(page.DailyBox.IsChecked);
        Assert.Equal(0, chosen); // To show a choice is not to choose.
        page.DailyBox.IsChecked = false;
        Assert.Equal((false, 1), (on, chosen));
    });

    [Fact]
    public void ReleaseNotesLoseTheirMarks() => Assert.Equal("Новое\n• Раз, два", UpdatePage.Plain("## Новое\r\n- **Раз**, два"));

    [Theory]
    [InlineData(900, "1 КБ")]
    [InlineData(118_000_000, "118 МБ")]
    [InlineData(2_500_000_000, "2,5 ГБ")]
    public void SizesAreReadable(long bytes, string text) => Ui.Run(() => Assert.Equal(text, UpdatePage.Size(bytes))); // There no other test changes the language meanwhile.

    private static void Press(Window window, Key key) => window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, key) { RoutedEvent = Keyboard.KeyDownEvent });

    private static IEnumerable<T> Inside<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) yield return found;
            foreach (var inner in Inside<T>(child)) yield return inner;
        }
    }

    /// <summary>GitHub from memory; null is a network that does not work.</summary>
    private sealed class Answer(string? json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) => json == null
            ? throw new HttpRequestException("no network") : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
    }
}
