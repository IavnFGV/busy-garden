using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BusyGarden.Gallery.Iris;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Support;
using BusyGarden.Wpf;
using BusyGarden.Wpf.Pages;
using Colors = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Gallery;

/// <summary>Pictures of everything in both themes, in the usual and in the smallest window. Nothing appears on the screen.</summary>
internal sealed class Shots(Theme theme, string folder, string? part = null)
{
    private const double Scale = 1.5, Outside = -20000;

    internal async Task Make()
    {
        Directory.CreateDirectory(folder);
        foreach (var choice in new[] { ThemeChoice.Light, ThemeChoice.Dark })
        {
            theme.Choose(choice);
            Card(new UpdateSheet(), "download-warm"); // The first one is slow and would show its moments too late.
            File.Delete(Path.Combine(folder, "download-warm.png"));
            Card(new UpdateSheet(), $"download-{(choice == ThemeChoice.Dark ? "dark" : "light")}");
            foreach (var flower in Flower.All.Where(flower => flower.Eye == null && FlowerLife.Of(flower).SignTurns.Count > 0))
                Card(new TurnSheet(flower, choice == ThemeChoice.Dark), $"{flower.Id}-turns-{(choice == ThemeChoice.Dark ? "dark" : "light")}");
            foreach (var flower in Flower.All.Where(flower => flower.Lantern != null))
                Card(new LanternSheet(flower).Paint(), $"{flower.Id}-frames-{(choice == ThemeChoice.Dark ? "dark" : "light")}");
            foreach (var flower in Flower.All.Where(flower => flower.Eye != null))
            {
                Card(new EyeSheet(flower).Paint(), $"{flower.Id}-frames-{(choice == ThemeChoice.Dark ? "dark" : "light")}");
                Card(new TraySheet(flower, choice == ThemeChoice.Dark), $"{flower.Id}-clock-{(choice == ThemeChoice.Dark ? "dark" : "light")}");
            }
        }
        if (part == "frames") return;
        Animations.User = false;
        Speech.Choose(LanguageChoice.English);
        theme.Choose(ThemeChoice.Light);
        await Windows("english-small", small: true);
        await Menus("english");
        Speech.Choose(LanguageChoice.Russian);
        foreach (var choice in new[] { ThemeChoice.Light, ThemeChoice.Dark })
        {
            theme.Choose(choice);
            var name = choice == ThemeChoice.Dark ? "dark" : "light";
            foreach (var small in new[] { false, true }) await Windows(name + (small ? "-small" : ""), small);
            await Menus(name);
            await Install(name);
            Card(TextHint.Preview("ghbdtn", "привет", 0), $"hint-start-{name}");
            Card(TextHint.Preview("ghbdtn", "привет", .5), $"hint-middle-{name}");
            Card(TextHint.Preview("ghbdtn", "привет", 1), $"hint-end-{name}");
        }
    }

    private async Task Windows(string name, bool small)
    {
        var window = new GalleryWindow(theme) { Left = Outside, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false };
        if (small) (window.Width, window.Height) = (window.MinWidth, window.MinHeight);
        window.Show();
        var names = new[] { "elements", "look", "update", "feedback", "about", "birdhouse" }.Concat(Flower.All.Select(flower => flower.Id)).ToArray();
        for (var i = 0; i < names.Length; i++)
        {
            window.Section = i;
            await Settle();
            Save(window, $"{names[i]}-{name}");
        }

        var (house, rehearsal) = (window.UpdateScreen.ProgressView, window.UpdateScreen.Rehearsal);
        (window.UpdateScreen.ProgressView, window.UpdateScreen.Rehearsal) = (null, null); // The flowers of the programs show it themselves.
        foreach (var page in window.FlowerPages.Where(page => page.ShowBoard != null))
        {
            window.Section = names.Length - Flower.All.Count + window.FlowerPages.ToList().IndexOf(page);
            await Settle();
            page.ShowBoard!();
            await Settle();
            Save(window, $"{RayView.GetFlower(page)!.Id}-board-{name}");
            // As in the program of this flower.
            var flower = RayView.GetFlower(page)!;
            RayView.SetFlower(window.UpdateScreen, flower);
            var colors = Theme.Colors(Colors.Current.Pair(flower.Pair ?? flower.Id), theme.Dark, flower);
            window.UpdateScreen.Resources.MergedDictionaries.Add(colors);
            window.Section = 2;
            await Settle();
            Save(window, $"{flower.Id}-update-{name}");
            window.UpdateScreen.Resources.MergedDictionaries.Remove(colors);
        }
        window.UpdateScreen.ClearValue(RayView.FlowerProperty);
        (window.UpdateScreen.Rehearsal, window.UpdateScreen.ProgressView) = (rehearsal, house);

        window.Section = 0;
        await Settle();
        Scroller(window)?.ScrollToEnd();
        await Settle();
        Save(window, $"elements-end-{name}");

        window.Section = 2;
        window.UpdateScreen.Preview();
        await Settle();
        Save(window, $"update-{name}");
        window.UpdateScreen.Preview(new DownloadProgress(118_000_000, 184_000_000));
        await Settle();
        Save(window, $"update-download-{name}");

        window.UpdateScreen.Preview(pressed: false);
        window.UpdateScreen.Failed("Установщик не завершил обновление. Скачайте и запустите его вручную.");
        await Settle();
        Save(window, $"update-failed-{name}");

        window.Section = 3;
        window.FeedbackScreen.Problem("Окно открылось не на том экране, где была кнопка.");
        window.FeedbackScreen.Add([() => Screenshot.FromBytes(Picture()), () => Screenshot.FromBytes(Picture())]);
        await Settle();
        Save(window, $"feedback-filled-{name}");
        window.CloseForGood();

        foreach (var hung in new[] { false, true })
        {
            var rescue = new RescueWindow("Витрина", new UpdateSource(Invented.App, Invented.Checker(true)), Invented.Feedback(), "Личного в журнале нет.", hung)
                { Left = Outside, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false };
            if (small) (rescue.Width, rescue.Height) = (rescue.MinWidth, rescue.MinHeight);
            rescue.Show();
            await Settle();
            Save(rescue, $"rescue-{(hung ? "hung-" : "")}{name}");
            rescue.CloseForGood();
        }
    }

    private async Task Menus(string name)
    {
        var menu = App.Menu(new Window(), () => { });
        (menu.Left, menu.Top) = (Outside, 0);
        menu.Show();
        await Settle();
        Save(menu, $"tray-{name}");
        menu.CloseForGood();

        // An open popup is always put on the screen, so the card is drawn without opening it.
        Card(ElementsPage.Fill(new ContextMenu()), $"menu-{name}");
        Card(new ToolTip { Content = "Подсказка: длинный текст переходит на вторую строку и не выходит за ширину карточки" }, $"tooltip-{name}");
    }

    /// <summary>The window of an installation: moments of a movie, everybody busy at its end, then a program that has none.</summary>
    private async Task Install(string name)
    {
        const int moments = 8, pixels = 288;
        var (row, movie, numbers) = (new StackPanel { Orientation = Orientation.Horizontal }, InstallExample.Movie(), InstallWindow.Numbers(2));
        foreach (var (draw, frames) in new[] { (movie.Draw, moments), (movie.Ready, 3), (null, 1) })
        {
            var sheet = await InstallWindow.Sheet(draw, null, frames, pixels);
            for (var i = 0; i < frames; i++)
            {
                var (card, share) = (InstallWindow.Card(out var place, out var number), frames == moments ? 100 * i / (moments - 1) : 100);
                row.Children.Add(new Grid { Margin = new Thickness(8), Children = { card, Part(sheet, i, pixels, pixels, place), Part(numbers, share, 144, 40, number) } });
            }
        }
        Card(row, $"install-{name}");

        static Image Part(BitmapSource sheet, int i, int width, int height, Point at) => new()
        {
            Width = width / 2, Height = height / 2, Margin = new Thickness(at.X, at.Y, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Source = new CroppedBitmap(sheet, new Int32Rect(i % 10 * width, i / 10 * height, width, height)),
        };
    }

    private void Card(FrameworkElement card, string name)
    {
        card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        card.Arrange(new Rect(card.DesiredSize));
        card.UpdateLayout();
        Save(card, card.RenderSize, name);
    }

    private void Save(Window window, string name) => Save((Visual)VisualTreeHelper.GetChild(window, 0), new Size(window.ActualWidth, window.ActualHeight), name);

    private void Save(Visual visual, Size size, string name)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * Scale), (int)Math.Ceiling(size.Height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        var back = new DrawingVisual();
        using (var canvas = back.RenderOpen()) // Instead of a desktop: the window is see-through around its corners.
            canvas.DrawRectangle(theme.Dark ? Brushes.DimGray : Brushes.LightSteelBlue, null, new Rect(size));
        bitmap.Render(back);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    private static byte[] Picture() => IconPicture.Png((canvas, size) =>
    {
        canvas.DrawRectangle(Brushes.WhiteSmoke, null, new Rect(0, 0, size, size));
        canvas.DrawRectangle(Brushes.CornflowerBlue, null, new Rect(size * .2, size * .35, size * .6, size * .3));
    }, 200);

    private static ScrollViewer? Scroller(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer { IsVisible: true, ScrollableHeight: > 0 } found) return found;
            if (Scroller(child) is { } inner) return inner;
        }
        return null;
    }

    private static async Task Settle()
    {
        for (var i = 0; i < 3; i++) await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }
}
