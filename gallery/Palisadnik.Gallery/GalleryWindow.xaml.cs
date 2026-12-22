using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using Palisadnik.Motion.Data;
using Palisadnik.Wpf;
using Palisadnik.Wpf.Pages;

namespace Palisadnik.Gallery;

public partial class GalleryWindow : PalisadnikWindow
{
    public GalleryWindow(Theme theme, bool newer = true)
    {
        InitializeComponent();
        Sign = new BirdhouseSign();
        VersionText.Text = $"Версия {UpdatePage.Title(Invented.App.Version)}";
        foreach (var (choice, name) in new[] { (ThemeChoice.System, "Как в Windows"), (ThemeChoice.Light, "Светлая"), (ThemeChoice.Dark, "Тёмная") })
            Add(Themes, "Themes", name, new TextBlock { Text = name }, choice == theme.Choice, () => theme.Choose(choice));
        foreach (var pair in Colors.Current.Pairs)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var dots = new[] { Dot(3), Dot(10) };
            void Paint()
            {
                var colors = Theme.Colors(pair, theme.Dark);
                (dots[0].Fill, dots[1].Fill) = ((System.Windows.Media.Brush)colors["Accent"], (System.Windows.Media.Brush)colors["Others"]);
            }
            theme.Changed += Paint;
            Closed += (_, _) => theme.Changed -= Paint;
            Paint();
            foreach (var dot in dots) row.Children.Add(dot);
            row.Children.Add(new TextBlock { Text = pair.Name });
            Add(Palettes, "Palettes", pair.Name, row, pair == theme.Pair, () => theme.ChoosePair(pair.Id));
        }

        UpdateScreen.Connect(new UpdateSource(Invented.App, Invented.Checker(newer)));
        FeedbackScreen.Connect(Invented.Feedback(), "В журнале только время и названия действий. Файлов и текстов в нём нет.");
        AboutScreen.Connect(new AboutInfo("Палисадник", "Показывает все общие окна, кнопки и меню на выдуманных данных.", Invented.App.Version,
            "Так бабушка автора называла свой садик, где росли и цветы, и огурцы. На знаке скворечник: в нём уживаются цветы, жуки и птицы, поэтому программы семьи не обязаны быть цветами.")
        {
            Links = [("Исходный код", new Uri("https://example.com/code")), ("Сообщить о проблеме", new Uri("https://example.com/issues"))],
            Licenses = "Программа открытая, лицензия AGPL-3.0.",
        }, new BirdhouseSign(), new NameView { Text = "Палисадник" });
        foreach (var flower in Flower.All)
        {
            Sections.Items.Add(new ListBoxItem { Content = flower.Name });
            Pages.Children.Add(new FlowerPage(flower) { Visibility = Visibility.Collapsed });
        }
        Section = 0;
    }

    internal int Section { get => Sections.SelectedIndex; set => Sections.SelectedIndex = value; }

    private void Select(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != Sections) return;
        for (var i = 0; i < Pages.Children.Count; i++) Pages.Children[i].Visibility = i == Section ? Visibility.Visible : Visibility.Collapsed;
        if (Pages.Children[Section] == UpdateScreen) UpdateScreen.Begin();
    }

    private static Ellipse Dot(double gap) => new() { Width = 14, Height = 14, Margin = new Thickness(0, 0, gap, 0) };

    private static void Add(Panel panel, string group, string name, object content, bool chosen, Action choose)
    {
        var button = new RadioButton { GroupName = group, Content = content, IsChecked = chosen };
        button.SetResourceReference(StyleProperty, "PaletteChoice");
        AutomationProperties.SetName(button, name);
        button.Checked += (_, _) => choose();
        panel.Children.Add(button);
    }
}
