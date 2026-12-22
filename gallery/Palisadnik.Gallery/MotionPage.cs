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
        string[] labels = ["Настройки", "Обновление", "Написать", "Открыть файл", "Переименовать", "Удалить", "Закрыть", "Ещё", "Вид", "Назад"];
        foreach (var icon in Enum.GetValues<MenuIcon>())
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(App.MenuSign(icon));
            row.Children.Add(new TextBlock { Text = labels[(int)icon], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
            icons.Children.Add(new Button { Content = row, Margin = new Thickness(0, 0, 6, 6) });
        }
    }
}
