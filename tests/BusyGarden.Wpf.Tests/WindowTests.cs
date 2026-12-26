using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using BusyGarden.Motion.Data;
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

    [Theory]
    [InlineData(false, "Программа закрылась из-за ошибки")]
    [InlineData(true, "Программа уже запущена, но не отвечает")]
    public async Task RescueSaysWhatHasHappened(bool hung, string words) => await Ui.Run(async () =>
    {
        var window = Ui.Hidden(new RescueWindow("Образец", new UpdateSource(App, new UpdateChecker(App, new Answer("[]"))), new Feedback(App, new Journal(App), new Answer("")), "Личного в журнале нет.", hung));
        await Ui.Settle();
        Assert.Equal(words, window.Heading.Text);
        window.Close();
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

    // Rule update-open.
    [Fact]
    public async Task OpenedPageAsksByItselfOnceForEveryOpening() => await Ui.Run(async () =>
    {
        var answer = new Changing("[]");
        var checker = new UpdateChecker(App, answer);
        await checker.CheckAsync(); // The daily check: its answer may be a day old.
        var page = new UpdatePage();
        page.Connect(new UpdateSource(App, checker));
        var window = Ui.Hidden(new BusyGardenWindow { Width = 900, Height = 640, Content = page });
        page.Begin();
        await Ui.Settle();
        Assert.Equal(2, answer.Asked);
        page.Visibility = Visibility.Collapsed; // Another section and back.
        page.Visibility = Visibility.Visible;
        page.Begin();
        await Ui.Settle();
        Assert.Equal(2, answer.Asked);
        answer.Body = Newer;
        window.Hide();
        window.Show(); // The program keeps its window and opens it on the same page.
        await Ui.Settle();
        Assert.Equal((3, "1.1.0, сборка 6"), (answer.Asked, page.NewText.Text));
        window.Hide();
        window.Show();
        page.Begin();
        await Ui.Settle();
        Assert.Equal(3, answer.Asked); // Already found.
        window.Close();
    });

    // Rule update-versions.
    [Fact]
    public async Task BothVersionsAreAlwaysNamed() => await Ui.Run(async () =>
    {
        foreach (var (body, next) in new[] { (Newer, "1.1.0, сборка 6"), (Newer.Replace(Next.Tag[1..], App.Version.Tag[1..]), "новее нет"), ("[]", "пока нет"), (null, "пока неизвестно") })
        {
            var page = new UpdatePage();
            page.Connect(new UpdateSource(App, new UpdateChecker(App, new Answer(body))));
            Assert.Equal(("1.0.0, сборка 5", "пока неизвестно"), (page.InstalledText.Text, page.NewText.Text));
            await page.CheckAsync();
            Assert.Equal(("1.0.0, сборка 5", next), (page.InstalledText.Text, page.NewText.Text));
        }
        var ready = await Offered();
        ready.Preview(new DownloadProgress(118, 184));
        Assert.Equal("1.1.0, сборка 6", ready.NewText.Text);
    });

    private sealed class Changing(string body) : HttpMessageHandler
    {
        internal string Body = body;
        internal int Asked;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Asked++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Body) });
        }
    }

    // Rule look-button-stays: a second click must not get into another button.
    [Fact]
    public async Task PressedButtonStaysInItsPlace() => await Ui.Run(async () =>
    {
        var page = await Offered();
        var window = Ui.Hidden(new BusyGardenWindow { Width = 900, Height = 640, Content = new Grid { Margin = new Thickness(222, 18, 22, 18), Children = { page } } });
        page.Preview();
        await Ui.Settle();
        Rect Place(FrameworkElement button) => button.TransformToAncestor(page).TransformBounds(new Rect(button.RenderSize));
        var (main, manual) = (Place(page.DownloadButton), Place(page.ManualButton));
        Assert.True(page.DownloadButton.IsEnabled);
        var moments = new (Action Go, bool Enabled, string Words)[]
        {
            (() => page.Preview(new DownloadProgress(118, 184)), false, "Обновить"),
            (() => page.Preview(pressed: false), true, "Перезапустить"),
            (() => page.Preview(pressed: true), false, "Перезапустить"),
        };
        foreach (var (go, enabled, words) in moments)
        {
            go();
            await Ui.Settle();
            Assert.Equal((true, enabled, words), (page.DownloadButton.IsVisible, page.DownloadButton.IsEnabled, (string)page.DownloadButton.Content));
            Assert.Equal((main, manual), (Place(page.DownloadButton), Place(page.ManualButton)));
        }
        window.Close();
    });

    [Fact]
    public async Task FailedInstallationOffersAReport() => await Ui.Run(async () =>
    {
        var (page, told) = (await Offered(), "");
        page.Failed("Не вышло.");
        Assert.Equal(("Не вышло.", false), (page.HowText.Text, page.ReportButton.Visibility == Visibility.Visible)); // Nobody would hear it.
        page.Connect(new UpdateSource(App, new UpdateChecker(App, new Answer(Newer))) { Report = words => told = words });
        Assert.Equal(Visibility.Visible, page.ReportButton.Visibility);
        page.ReportButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.Equal("Не вышло.", told);
    });

    [Fact]
    public async Task RehearsalGoesTheWholeWayAndBack() => await Ui.Run(async () =>
    {
        var (page, played, picture) = (await Offered(), 0, new Border());
        page.Rehearsal = () => { played++; return Task.CompletedTask; };
        page.ProgressView = picture;
        page.Preview();
        Assert.Equal((picture, Visibility.Collapsed), (page.ProgressPlace.Content, page.LiveFlower.Visibility)); // Not the flower of another program.
        void Press(Button button) => button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        async Task Until(string words)
        {
            for (var i = 0; i < 200 && !(page.DownloadButton.IsEnabled && (string)page.DownloadButton.Content == words); i++) await Task.Delay(100);
            Assert.Equal((true, words), (page.DownloadButton.IsEnabled, (string)page.DownloadButton.Content));
        }
        Press(page.DownloadButton);
        await Task.Delay(300);
        Press(page.CancelButton);
        await Until("Продолжить");
        Press(page.DownloadButton);
        await Until("Перезапустить");
        Assert.Equal(0, played);
        Press(page.DownloadButton);
        await Until("Обновить");
        Assert.Equal(1, played);
    });

    // Rule update-flower: for every flower, those to come too.
    [Fact]
    public async Task EveryFlowerShowsTheDownloadItself() => await Ui.Run(async () =>
    {
        foreach (var flower in Flower.All)
        {
            var page = await Offered();
            RayView.SetFlower(page, flower);
            var window = Ui.Hidden(new BusyGardenWindow { Width = 900, Height = 640, Content = page });
            await Ui.Settle();
            var before = Picture(page.LiveFlower);
            page.Preview(new DownloadProgress(20, 100));
            var some = await Other(page.LiveFlower, before, $"{flower.Id}: the flower does not change");
            page.Preview(new DownloadProgress(80, 100));
            await Other(page.LiveFlower, some, $"{flower.Id}: the share is not seen");
            Assert.True(page.LiveFlower.IsVisible, flower.Id);
            Assert.Empty(Inside<ProgressBar>(page));
            page.ProgressView = new Border(); // Two pictures of one download would be too many.
            Assert.False(page.LiveFlower.IsVisible);
            window.Close();
        }
    });

    private static string Newer => $$"""
        [{ "draft": false, "prerelease": false, "tag_name": "{{Next.Tag}}", "published_at": "2026-12-18T10:00:00Z", "body": "Новое",
           "assets": [{ "name": "Sample-{{Next.Tag[1..]}}-win-x64-setup.exe", "state": "uploaded" }] }]
        """;
    private static readonly BuildVersion Next = new(1, 1, 0, 6);

    // Another test may have switched the animation on meanwhile: then the first frame is still the old picture.
    private static async Task<byte[]> Other(FrameworkElement of, byte[] than, string why)
    {
        for (var i = 0; i < 40; i++)
        {
            await Ui.Settle();
            if (Picture(of) is var now && !now.SequenceEqual(than)) return now;
            await Task.Delay(50);
        }
        throw new Xunit.Sdk.XunitException(why);
    }

    private static byte[] Picture(FrameworkElement of)
    {
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(900, 200, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(of);
        var bytes = new byte[900 * 200 * 4];
        bitmap.CopyPixels(bytes, 900 * 4, 0);
        return bytes;
    }

    private static async Task<UpdatePage> Offered()
    {
        var page = new UpdatePage();
        page.Connect(new UpdateSource(App, new UpdateChecker(App, new Answer(Newer))));
        await page.CheckAsync();
        Assert.Equal(Visibility.Visible, page.DownloadButton.Visibility);
        return page;
    }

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
