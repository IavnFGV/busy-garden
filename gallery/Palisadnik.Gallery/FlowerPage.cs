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
        Paint(this, flower);
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        Content = panel;

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var enabled = new CheckBox { Content = "Анимация", VerticalAlignment = VerticalAlignment.Center };
        enabled.Checked += (_, _) => Animations.User = true;
        enabled.Unchecked += (_, _) => Animations.User = false;
        IsVisibleChanged += (_, _) => enabled.IsChecked = Animations.User;
        DockPanel.SetDock(enabled, Dock.Right);
        top.Children.Add(enabled);
        top.Children.Add(Words(flower.Name, "PageText"));
        panel.Children.Add(top);

        Add(panel, "В шапке и название", "Наведите мышь на цветок. Кнопка складывает из него название.");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var word = new NameView { Text = flower.Name, Width = 170, Height = 54, Margin = new Thickness(8, 0, 8, 0) };
        row.Children.Add(new FlowerSign { BloomOnHover = true, Width = 72, Height = 72 });
        row.Children.Add(word);
        row.Children.Add(Button("Сложить название", word.Animate));
        panel.Children.Add(row);

        Add(panel, "Полёт окна", "Значок летит в шапку, при закрытии – обратно.");
        PalisadnikWindow? demo = null;
        Button open = null!;
        open = Button("Открыть окно", () =>
        {
            if (demo == null)
            {
                demo = new PalisadnikWindow
                {
                    Title = "Полёт окна", Width = 400, Height = 240, Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Sign = new FlowerSign { BloomOnHover = true },
                    Content = new TextBlock { Text = "Закройте окно, чтобы увидеть обратный полёт.", Margin = new Thickness(22), TextWrapping = TextWrapping.Wrap },
                };
                RayView.SetFlower(demo, flower);
                Paint(demo, flower);
                demo.Closed += (_, _) => demo = null;
            }
            demo.OpenFrom(open);
        });
        Sign.SetIcon(open, "settings");
        panel.Children.Add(open);

        if (flower.Id == "iris")
        {
            Add(panel, "Сцена программы: черновик", "Подсказка у исправленного слова. Рисует её сама программа, здесь только проба.");
            Button fix = null!;
            fix = Button("Исправить слово", () => TextHint.Show(new Rect(fix.PointToScreen(new Point()),
                fix.PointToScreen(new Point(fix.ActualWidth, fix.ActualHeight))), "ghbdtn", "привет"));
            panel.Children.Add(fix);
        }

        Add(panel, "Значки", "Под мышью значок собирается в цветок и возвращается, когда мышь ушла.");
        var icons = new WrapPanel();
        foreach (var icon in Icons.All)
        {
            var button = new Button { Content = icon.Name, Margin = new Thickness(0, 0, 6, 6) };
            Sign.SetIcon(button, icon.Id);
            icons.Children.Add(button);
        }
        panel.Children.Add(icons);
    }

    // A program has one pair of colors, only the gallery shows several flowers at once.
    private static void Paint(FrameworkElement at, Flower flower)
    {
        if (Theme.Current is not { } theme) return;
        void Fill()
        {
            at.Resources.MergedDictionaries.Clear();
            if (!theme.Contrast) at.Resources.MergedDictionaries.Add(Theme.Colors(Colors.Current.Pair(flower.Pair ?? flower.Id), theme.Dark));
        }
        at.Loaded += (_, _) => { theme.Changed -= Fill; theme.Changed += Fill; Fill(); };
        at.Unloaded += (_, _) => theme.Changed -= Fill;
        Fill();
    }

    private static void Add(Panel panel, string title, string note)
    {
        var head = Words(title, "SectionText");
        head.Margin = new Thickness(0, 12, 0, 2);
        panel.Children.Add(head);
        var line = Words(note, "NoteText");
        line.Margin = new Thickness(0, 0, 0, 6);
        panel.Children.Add(line);
    }

    private static TextBlock Words(string text, string style)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(StyleProperty, style);
        return block;
    }

    private static Button Button(string text, Action click)
    {
        var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) => click();
        return button;
    }
}
