using System.Windows;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;

namespace BusyGarden.Gallery;

/// <summary>Everything of the library in one window, with invented data and without the network. --shot folder: pictures and exit, with "frames" only the sheets of flowers; --film folder part parts: frames for README and exit.</summary>
public partial class App : Application
{
    private TrayIcon? tray;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Speech.Load(typeof(App).Assembly);
        var theme = Theme.Attach(this, "iris", "sea");
        // An icon of a program itself, with its own color.
        Icons.Register("""
            [{ "id": "sample", "class": "object", "name": "Свой цвет", "english": "Own color", "color": "Record", "lines": [
              { "points": [[-0.45, -0.45], [0.45, -0.45]] }, { "points": [[0.45, -0.45], [0.45, 0.45]] }, { "points": [[0.45, 0.45], [-0.45, 0.45]] },
              { "points": [[-0.45, 0.45], [-0.45, -0.45]] }, { "points": [[-0.2, 0], [0.2, 0]], "hero": true }] }]
            """);
        if (e.Args is [("--shot" or "--film") and var mode, var folder, .. var part])
        {
            try { if (mode == "--film") Film.Make(folder, int.Parse(part[0]), int.Parse(part[1])); else await new Shots(theme, folder, part.FirstOrDefault()).Make(); }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                Environment.ExitCode = 1;
            }
            Shutdown(Environment.ExitCode);
            return;
        }

        GalleryWindow window = null!;
        TrayMenu menu = null!;
        void Dress() => window.Icon = IconPicture.ForWindow((canvas, size) => DrawIcon(canvas, size, theme.IconColors));
        void Open(GalleryWindow? old)
        {
            window = new GalleryWindow(theme) { HideOnClose = true };
            menu = Menu(window, Shutdown);
            window.Retold += () => Open(window);
            if (old != null)
            {
                (window.WindowStartupLocation, window.Left, window.Top, window.Width, window.Height) = (WindowStartupLocation.Manual, old.Left, old.Top, old.Width, old.Height);
                window.Section = old.Section;
            }
            Dress();
            window.Show();
            old?.CloseForGood();
        }
        Open(null);
        tray = new TrayIcon((canvas, size) => DrawIcon(canvas, size, theme.IconColors), "Деловой сад · Busy Garden");
        tray.MenuAsked += () => menu.Toggle(tray.Bounds());
        tray.OpenAsked += () =>
        {
            menu.Dismiss();
            window.Show();
            window.Activate();
        };
        theme.IconChanged += Dress;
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
        var menu = new TrayMenu(Speech.Text("app.name")) { Sign = new BirdhouseSign(), Unwatched = Environment.GetCommandLineArgs().Contains("--shot") };
        menu.SetState(Speech.Text("tray.state"), Speech.Text("tray.about"));
        menu.Items =
        [
            new(Speech.Text("action.stop"), () => menu.SetState(null)) { Icon = "stop" },
            new(Speech.Text("action.open-garden"), Open) { Icon = "open-file" },
            new(Speech.Text("action.disabled"), Open) { Icon = "add", Enabled = false },
            new(Speech.Text("settings.title"), Open) { Icon = "settings", Dot = Speech.Text("update.is-new") },
            new(Speech.Text("action.exit"), exit) { Separated = true },
        ];
        return menu;
    }

    private static void DrawIcon(System.Windows.Media.DrawingContext canvas, int size, (System.Windows.Media.Color, System.Windows.Media.Color, System.Windows.Media.Color) colors) =>
        Birdhouse.Draw(canvas, new Rect(0, 0, size, size), size < 48 ? Math.Min(size, Birdhouse.Full - 1) : size, colors, Theme.TaskbarDark, SystemParameters.HighContrast);
}
