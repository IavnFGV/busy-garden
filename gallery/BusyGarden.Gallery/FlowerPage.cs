using System.Windows;
using System.Windows.Controls;
using BusyGarden.Gallery.Iris;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;

namespace BusyGarden.Gallery;

/// <summary>Everything one flower can do. The page comes by itself for every flower of data/flowers.</summary>
public sealed class FlowerPage : ScrollViewer
{
    public FlowerPage(Flower flower)
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Focusable = false;
        RayView.SetFlower(this, flower);
        var colors = new PairPicker(flower.Pair ?? (Colors.Current.Pairs.Any(pair => pair.Id == flower.Id) ? flower.Id : null)) { ChangesTheme = false };
        var fill = Paint(this, flower, () => colors.Selected);
        colors.Chosen += _ => fill();
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        Content = panel;

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var enabled = new CheckBox { Content = Speech.Text("view.animation"), VerticalAlignment = VerticalAlignment.Center };
        enabled.Checked += (_, _) => Animations.User = true;
        enabled.Unchecked += (_, _) => Animations.User = false;
        IsVisibleChanged += (_, _) => enabled.IsChecked = Animations.User;
        DockPanel.SetDock(enabled, Dock.Right);
        top.Children.Add(enabled);
        top.Children.Add(Words(flower.Title, "PageText"));
        panel.Children.Add(top);

        Add(panel, Speech.Text("flower.sign"), Speech.Text("flower.sign-about"));
        // Both languages at once: the author approves the two names together.
        panel.Children.Add(new FlowerSign { BloomOnHover = true, Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left });
        foreach (var name in new[] { flower.Name, flower.English })
            panel.Children.Add(NameLine(new NameView { Text = name }, Speech.Text("flower.hide-name")));

        if (flower.Lantern != null) Lantern(panel);
        if (flower.Eye != null) Board(panel, flower);
        Download(panel);

        Add(panel, Speech.Text("flower.colors"), Speech.Text("flower.colors-about"));
        panel.Children.Add(colors);

        Add(panel, Speech.Text("flight.title"), Speech.Text("flight.about"));
        BusyGardenWindow? demo = null;
        Button open = null!;
        open = Button(Speech.Text("flight.open"), () =>
        {
            if (demo == null)
            {
                demo = new BusyGardenWindow
                {
                    Title = Speech.Text("flight.title"), Width = 400, Height = 240, Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Sign = new FlowerSign { BloomOnHover = true },
                    Content = new TextBlock { Text = Speech.Text("flight.close-hint"), Margin = new Thickness(22), TextWrapping = TextWrapping.Wrap },
                };
                RayView.SetFlower(demo, flower);
                Paint(demo, flower, () => colors.Selected);
                demo.Closed += (_, _) => demo = null;
            }
            demo.OpenFrom(open);
        });
        Sign.SetIcon(open, "settings");
        panel.Children.Add(open);

        if (flower.Id == "iris")
        {
            Add(panel, Speech.Text("scene.title"), Speech.Text("scene.about"));
            Button fix = null!;
            fix = Button(Speech.Text("scene.correct"), () => TextHint.Show(new Rect(fix.PointToScreen(new Point()),
                fix.PointToScreen(new Point(fix.ActualWidth, fix.ActualHeight))), "ghbdtn", "привет"));
            panel.Children.Add(fix);
        }

        Add(panel, Speech.Text("icons.title"), Speech.Text("icons.about"));
        var icons = new WrapPanel();
        foreach (var icon in Icons.All)
        {
            var button = new Button { Content = icon.Title, Margin = new Thickness(0, 0, 6, 6) };
            Sign.SetIcon(button, icon.Id);
            icons.Children.Add(button);
        }
        panel.Children.Add(icons);
    }

    private static FlowerSign Big(IFlowerStage stage) => new() { BloomOnHover = true, Width = 130, Height = 130, Stage = stage, HorizontalAlignment = HorizontalAlignment.Left };

    // What a program shows with a lantern of its work, by the table LT of data/motion.json.
    private static void Lantern(Panel panel)
    {
        var (state, on) = (new LanternState(true, RayMotion.Current), true);

        Add(panel, Speech.Text("work.title"), Speech.Text("work.about"));
        panel.Children.Add(Big(state));
        panel.Children.Add(Button(Speech.Text("work.toggle"), () => state.Work(on = !on, Animations.Now)));
    }

    // Every flower shows a download with itself, by the table UP.
    private static void Download(Panel panel)
    {
        var (update, share) = (new FlowerUpdate(RayMotion.Current), -1.0);
        Add(panel, Speech.Text("download.title"), Speech.Text("download.about"));
        panel.Children.Add(Big(update));
        var file = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        file.Tick += (_, _) =>
        {
            update.Share(share += .025, Animations.Now);
            if (share < 1) return;
            file.Stop();
            update.Done(Animations.Now);
        };
        panel.Unloaded += (_, _) => file.Stop();
        panel.Children.Add(Button(Speech.Text("download.start"), () =>
        {
            if (update.State is "готово" or "собирается") update.Restarted(Animations.Now);
            update.Check(Animations.Now);
            update.Answer(true, Animations.Now);
            update.Download(Animations.Now);
            share = 0;
            file.Start();
        }));
    }

    /// <summary>For the pictures: one chat waits, and the board is on the screen. Null for a flower without an eye.</summary>
    internal Action? ShowBoard { get; private set; }

    // What a program shows with an eye: invented chats around it, a click makes one wait or answers it. The table is OC of data/motion.json.
    private void Board(Panel panel, Flower flower)
    {
        var place = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        var sign = new FlowerSign { BloomOnHover = true, Width = 130, Height = 130, Margin = new Thickness(8, 0, 8, 8) };
        var chats = new[] { Speech.Text("board.chat-1"), Speech.Text("board.chat-2"), Speech.Text("board.chat-3") };
        var cards = new Dictionary<string, Button>();
        var state = new EyeState(flower, RayMotion.Current, id =>
        {
            if (!cards[id].IsLoaded) return default;
            var way = Middle(cards[id]) - Middle(sign);
            return (way.X, way.Y);
        });
        var clock = new EyeState(flower, RayMotion.Current); // Near the clock there is nowhere to look: the same chats, only the lid.
        void Answer(string chat)
        {
            state.Answered(chat, Animations.Now);
            clock.Answered(chat, Animations.Now);
        }
        Point Middle(FrameworkElement at) => at.TranslatePoint(new Point(at.ActualWidth / 2, at.ActualHeight / 2), place);
        void Tell(string chat)
        {
            var waits = state.Waiting.Contains(chat);
            cards[chat].Content = $"{chat}\n{(waits ? Speech.Text("board.waits") : Speech.Text("board.works"))}";
            ((Border)cards[chat].Parent).SetResourceReference(Border.BackgroundProperty, waits ? "Tint" : "Raised");
        }
        foreach (var width in new[] { 120.0, double.NaN, 120 }) place.ColumnDefinitions.Add(new() { Width = double.IsNaN(width) ? GridLength.Auto : new(width) });
        for (var i = 0; i < 2; i++) place.RowDefinitions.Add(new() { Height = GridLength.Auto });
        foreach (var (chat, i) in chats.Select((chat, i) => (chat, i)))
        {
            var card = cards[chat] = new Button { Height = 56, HorizontalAlignment = HorizontalAlignment.Stretch };
            var edge = new Border { Child = card, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), VerticalAlignment = VerticalAlignment.Center };
            edge.SetResourceReference(Border.BorderBrushProperty, "Line");
            card.Click += (_, _) =>
            {
                if (state.Waiting.Contains(chat)) Answer(chat);
                else
                {
                    state.Waits(chat, Animations.Now);
                    clock.Waits(chat, Animations.Now);
                }
                Tell(chat);
            };
            Grid.SetColumn(edge, i == 0 ? 0 : i == 1 ? 2 : 1);
            Grid.SetRow(edge, i == 2 ? 1 : 0);
            place.Children.Add(edge);
            Tell(chat);
        }
        Grid.SetColumn(sign, 1);
        place.Children.Add(sign);
        sign.Stage = state;

        Add(panel, Speech.Text("board.title"), Speech.Text("board.about"));
        var title = panel.Children[^1];
        ShowBoard = () =>
        {
            cards[chats[1]].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            ScrollToVerticalOffset(title.TranslatePoint(new Point(), panel).Y - 40);
        };
        panel.Children.Add(place);
        panel.Children.Add(Button(Speech.Text("board.answer-all"), () =>
        {
            foreach (var chat in state.Waiting.Reverse().ToArray()) Answer(chat);
            foreach (var chat in chats) Tell(chat);
        }));

        Add(panel, Speech.Text("clock.title"), Speech.Text("clock.about"));
        var small = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        foreach (var size in new[] { 16, 20, 24, 32, 48 })
            small.Children.Add(new FlowerSign { Width = size, Height = size, Stage = clock, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center });
        panel.Children.Add(small);
    }

    // A program has one pair of colors, only the gallery shows several flowers at once.
    // Returns what to call when the pair has changed.
    private static Action Paint(FrameworkElement at, Flower flower, Func<string> pair)
    {
        if (Theme.Current is not { } theme) return () => { };
        void Fill()
        {
            at.Resources.MergedDictionaries.Clear();
            if (!theme.Contrast) at.Resources.MergedDictionaries.Add(Theme.Colors(Colors.Current.Pair(pair()), theme.Dark, flower));
        }
        at.Loaded += (_, _) => { theme.Changed -= Fill; theme.Changed += Fill; Fill(); };
        at.Unloaded += (_, _) => theme.Changed -= Fill;
        Fill();
        return Fill;
    }

    /// <summary>A sign with its name and a button that hides the name and shows it again.</summary>
    internal static UIElement NameLine(NameView name, string hide)
    {
        name.Height = 60;
        name.Margin = new Thickness(0, 4, 8, 4);
        Button turn = null!;
        turn = Button(hide, () =>
        {
            if (name.Folded) name.Animate(); else name.Fold();
            turn.Content = name.Folded ? Speech.Text("flower.show-name") : hide;
        });
        turn.VerticalAlignment = VerticalAlignment.Center;
        var line = new WrapPanel();
        line.Children.Add(name);
        line.Children.Add(turn);
        return line;
    }

    internal static void Add(Panel panel, string title, string note)
    {
        var head = Words(title, "SectionText");
        head.Margin = new Thickness(0, 12, 0, 2);
        panel.Children.Add(head);
        var line = Words(note, "NoteText");
        line.Margin = new Thickness(0, 0, 0, 6);
        panel.Children.Add(line);
    }

    internal static TextBlock Words(string text, string style)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(StyleProperty, style);
        return block;
    }

    internal static Button Button(string text, Action click)
    {
        var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) => click();
        return button;
    }
}
