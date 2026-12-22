using System.Windows;
using System.Windows.Controls;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;
using Palisadnik.Wpf;

namespace Palisadnik.Gallery;

public sealed class MotionPage : ScrollViewer
{
    public MotionPage()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var panel = new StackPanel();
        Content = panel;
        var title = new TextBlock { Text = "Движение" };
        title.SetResourceReference(StyleProperty, "PageText");
        panel.Children.Add(title);
        var enabled = new CheckBox { Content = "Анимация", IsChecked = Animations.User, Margin = new Thickness(0, 8, 0, 12) };
        enabled.Checked += (_, _) => Animations.User = true;
        enabled.Unchecked += (_, _) => Animations.User = false;
        panel.Children.Add(enabled);
        var open = new Button { Content = "Открыть окно", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
        Sign.SetIcon(open, "settings");
        PalisadnikWindow? demo = null;
        open.Click += (_, _) =>
        {
            if (demo == null)
            {
                demo = new PalisadnikWindow { Title = "Полёт окна", Width = 400, Height = 240,
                    Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Sign = new FlowerSign(), Content = new TextBlock { Text = "Закройте окно, чтобы увидеть обратный полёт." } };
                demo.Closed += (_, _) => demo = null;
            }
            demo.OpenFrom(open);
        };
        panel.Children.Add(open);
        var fix = new Button { Content = "Исправить слово", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
        fix.Click += (_, _) => TextHint.Show(new Rect(fix.PointToScreen(new Point()), fix.PointToScreen(new Point(fix.ActualWidth, fix.ActualHeight))), "ghbdtn", "привет");
        panel.Children.Add(fix);
        foreach (var (id, name, hero) in new[] { ("iris", "Ирис", (2, 1)), ("daisy", "Ромашка", (0, 0)) })
        {
            var flower = Flower.Get(id);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            if (Theme.Current is { } theme)
            {
                void Paint()
                {
                    row.Resources.MergedDictionaries.Clear();
                    row.Resources.MergedDictionaries.Add(Theme.Colors(Colors.Current.Pair(id == "daisy" ? "ink" : id), theme.Dark));
                }
                row.Loaded += (_, _) => { theme.Changed += Paint; Paint(); };
                row.Unloaded += (_, _) => theme.Changed -= Paint;
                Paint();
            }
            var sign = new FlowerSign { Flower = flower, BloomOnHover = true, Width = 72, Height = 72 };
            var word = new NameView { Flower = flower, Hero = hero, Text = name, Width = 170, Height = 54 };
            var show = new Button { Content = "Показать", VerticalAlignment = VerticalAlignment.Center };
            show.Click += (_, _) => word.Animate();
            row.Children.Add(sign);
            row.Children.Add(word);
            row.Children.Add(show);
            panel.Children.Add(row);
        }
        var icons = new WrapPanel();
        panel.Children.Add(icons);
        foreach (var icon in Icons.All)
        {
            var button = new Button { Content = icon.Name, Margin = new Thickness(0, 0, 6, 6) };
            Sign.SetIcon(button, icon.Id);
            icons.Children.Add(button);
        }
    }
}
