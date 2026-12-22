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
        VersionText.Text = Speech.Of($"Версия {UpdatePage.Title(Invented.App.Version)}", $"Version {UpdatePage.Title(Invented.App.Version)}");
        foreach (var (choice, name) in new[] { (ThemeChoice.System, Speech.Of("Как в Windows", "As in Windows")), (ThemeChoice.Light, Speech.Of("Светлая", "Light")), (ThemeChoice.Dark, Speech.Of("Тёмная", "Dark")) })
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
            row.Children.Add(new TextBlock { Text = pair.Title });
            Add(Palettes, "Palettes", pair.Title, row, pair == theme.Pair, () => theme.ChoosePair(pair.Id));
        }

        foreach (var (choice, own) in new[] { (LanguageChoice.System, Speech.Of("Как в Windows", "As in Windows")), (LanguageChoice.Russian, "Русский"), (LanguageChoice.English, "English") })
            Add(Languages, "Languages", own, new TextBlock { Text = own }, choice == Speech.Choice, () => { Speech.Choose(choice); Dispatcher.BeginInvoke(() => Retold?.Invoke()); });

        UpdateScreen.Connect(new UpdateSource(Invented.App, Invented.Checker(newer)));
        FeedbackScreen.Connect(Invented.Feedback(), Speech.Of("В журнале только время и названия действий. Файлов и текстов в нём нет.", "The journal has only times and names of actions, no files and no texts."));
        var title = Speech.Of("Палисадник", "Garden");
        AboutScreen.Connect(new AboutInfo(title, Speech.Of("Показывает все общие окна, кнопки и меню на выдуманных данных.", "Shows all the shared windows, buttons and menus with invented data."), Invented.App.Version,
            Speech.Of(
                "Так бабушка автора называла свой садик, где росли и цветы, и огурцы. На знаке скворечник: в нём уживаются цветы, жуки и птицы, поэтому программы семьи не обязаны быть цветами.",
                "The author’s grandmother had a little garden behind a fence, with flowers and cucumbers side by side. These programs are small too and always at hand. On the sign is a birdhouse: flowers, beetles and birds live there together, so a program does not have to be a flower."))
        {
            Links = [(Speech.Of("Исходный код", "Source code"), new Uri("https://example.com/code")), (Speech.Of("Сообщить о проблеме", "Report a problem"), new Uri("https://example.com/issues"))],
            Licenses = Speech.Of("Программа открытая, лицензия AGPL-3.0.", "Open source, AGPL-3.0 licence."),
        }, new BirdhouseSign(), new NameView { Text = title });
        Sections.Items.Add(new ListBoxItem { Content = Speech.Of("Палисадник", "Pocket Garden") });
        Pages.Children.Add(new BirdhousePage { Visibility = Visibility.Collapsed });
        foreach (var flower in Flower.All)
        {
            Sections.Items.Add(new ListBoxItem { Content = flower.Title });
            Pages.Children.Add(new FlowerPage(flower) { Visibility = Visibility.Collapsed });
        }
        Section = 0;
    }

    /// <summary>Another language: the texts are in new windows only.</summary>
    internal event Action? Retold;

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
