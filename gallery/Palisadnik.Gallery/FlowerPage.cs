using System.Windows;
using System.Windows.Controls;
using Palisadnik.Gallery.Iris;
using Palisadnik.Motion.Data;
using Palisadnik.Wpf;

namespace Palisadnik.Gallery;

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
        var enabled = new CheckBox { Content = Speech.Of("Анимация", "Animation"), VerticalAlignment = VerticalAlignment.Center };
        enabled.Checked += (_, _) => Animations.User = true;
        enabled.Unchecked += (_, _) => Animations.User = false;
        IsVisibleChanged += (_, _) => enabled.IsChecked = Animations.User;
        DockPanel.SetDock(enabled, Dock.Right);
        top.Children.Add(enabled);
        top.Children.Add(Words(flower.Title, "PageText"));
        panel.Children.Add(top);

        Add(panel, Speech.Of("В шапке и название", "In the header and as a name"), Speech.Of("Наведите мышь на цветок. Кнопка прячет название в цветок и выпускает обратно.", "Point at the flower. The button hides the name in the flower and lets it out."));
        // Both languages at once: the author approves the two names together.
        panel.Children.Add(new FlowerSign { BloomOnHover = true, Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left });
        foreach (var name in new[] { flower.Name, flower.English })
            panel.Children.Add(NameLine(new NameView { Text = name }, Speech.Of("Спрятать в цветок", "Hide in the flower")));

        Add(panel, Speech.Of("Цвета", "Colors"), Speech.Of("Первая пара – от цветка, человек вправе взять любую. Герой свой цвет не меняет.", "The first pair comes from the flower, the user may take any. The hero keeps its color."));
        panel.Children.Add(colors);

        Add(panel, Speech.Of("Полёт окна", "Flight of a window"), Speech.Of("Значок летит в шапку, при закрытии – обратно.", "The icon flies to the header, and back when the window closes."));
        PalisadnikWindow? demo = null;
        Button open = null!;
        open = Button(Speech.Of("Открыть окно", "Open a window"), () =>
        {
            if (demo == null)
            {
                demo = new PalisadnikWindow
                {
                    Title = Speech.Of("Полёт окна", "Flight of a window"), Width = 400, Height = 240, Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Sign = new FlowerSign { BloomOnHover = true },
                    Content = new TextBlock { Text = Speech.Of("Закройте окно, чтобы увидеть обратный полёт.", "Close the window to see the flight back."), Margin = new Thickness(22), TextWrapping = TextWrapping.Wrap },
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
            Add(panel, Speech.Of("Сцена программы: черновик", "Scene of the program: a draft"), Speech.Of("Подсказка у исправленного слова. Рисует её сама программа, здесь только проба.", "A hint near the corrected word. The program draws it itself, this is only a try."));
            Button fix = null!;
            fix = Button(Speech.Of("Исправить слово", "Correct a word"), () => TextHint.Show(new Rect(fix.PointToScreen(new Point()),
                fix.PointToScreen(new Point(fix.ActualWidth, fix.ActualHeight))), "ghbdtn", "привет"));
            panel.Children.Add(fix);
        }

        Add(panel, Speech.Of("Значки", "Icons"), Speech.Of("Под мышью значок собирается в цветок и возвращается, когда мышь ушла.", "Under the mouse an icon gathers into the flower and comes back when the mouse is gone."));
        var icons = new WrapPanel();
        foreach (var icon in Icons.All)
        {
            var button = new Button { Content = icon.Title, Margin = new Thickness(0, 0, 6, 6) };
            Sign.SetIcon(button, icon.Id);
            icons.Children.Add(button);
        }
        panel.Children.Add(icons);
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
            turn.Content = name.Folded ? Speech.Of("Показать название", "Show the name") : hide;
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
