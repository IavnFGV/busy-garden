using System.Windows;
using Palisadnik.Motion.Data;
using Palisadnik.Wpf;

namespace Palisadnik.Gallery;

/// <summary>Everything of the library in one window, with invented data and without the network. --shot folder: pictures and exit.</summary>
public partial class App : Application
{
    private TrayIcon? tray;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var theme = Theme.Attach(this, "iris");
        if (e.Args is ["--shot", var folder, ..])
        {
            try { await new Shots(theme, folder).Make(); }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                Environment.ExitCode = 1;
            }
            Shutdown(Environment.ExitCode);
            return;
        }

        var window = new GalleryWindow(theme) { HideOnClose = true };
        var menu = Menu(window, Shutdown);
        tray = new TrayIcon((canvas, size) => FlowerSign.DrawIcon(canvas, size, theme.IconColors), "Витрина: открыта");
        tray.MenuAsked += () => menu.Toggle(tray.Bounds());
        void Dress() => window.Icon = IconPicture.ForWindow((canvas, size) => FlowerSign.DrawIcon(canvas, size, theme.IconColors));
        theme.IconChanged += Dress;
        Dress();
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        tray?.Dispose();
        base.OnExit(e);
    }

    internal static TrayMenu Menu(Window window, Action exit)
    {
        void Open()
        {
            window.Show();
            window.Activate();
        }
        var menu = new TrayMenu("Витрина") { Sign = new FlowerSign(), Unwatched = Environment.GetCommandLineArgs().Contains("--shot") };
        menu.SetState("Образец работы · 12:07", "Окно можно спрятать, работа идёт дальше");
        menu.Items =
        [
            new("Остановить", () => menu.SetState(null)) { Icon = Glyph("M3,3 H15 V15 H3 Z") },
            new("Открыть витрину", Open) { Icon = Glyph("M2,4 H16 V15 H2 Z M2,8 H16") },
            new("Недоступное действие", Open) { Icon = Glyph("M9,2 V16 M2,9 H16"), Enabled = false },
            new("Настройки", Open) { Icon = Glyph("M2,5 H16 M2,13 H16 M6,3 V7 M12,11 V15"), Dot = "есть новая версия" },
            new("Выйти", exit) { Separated = true },
        ];
        return menu;
    }

    internal static FrameworkElement Glyph(string data)
    {
        var path = new System.Windows.Shapes.Path
        {
            Data = System.Windows.Media.Geometry.Parse(data), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        path.SetResourceReference(FrameworkElement.StyleProperty, "Icon");
        return new System.Windows.Controls.Grid { Children = { path } };
    }
}
