using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using BusyGarden.Wpf.Pages;

namespace BusyGarden.Gallery;

public partial class GalleryWindow : BusyGardenWindow
{
    public GalleryWindow(Theme theme, bool newer = true)
    {
        InitializeComponent();
        Sign = new BirdhouseSign();
        VersionText.Text = Speech.Of($"Версия {UpdatePage.Title(Invented.App.Version)}", $"Version {UpdatePage.Title(Invented.App.Version)}");
        foreach (var (choice, name) in new[] { (ThemeChoice.System, Speech.Of("Как в Windows", "As in Windows")), (ThemeChoice.Light, Speech.Of("Светлая", "Light")), (ThemeChoice.Dark, Speech.Of("Тёмная", "Dark")) })
            Add(Themes, "Themes", name, new TextBlock { Text = name }, choice == theme.Choice, () => theme.Choose(choice));
        Palettes.Children.Add(new PairPicker());
        foreach (var (choice, own) in new[] { (LanguageChoice.System, Speech.Of("Как в Windows", "As in Windows")), (LanguageChoice.Russian, "Русский"), (LanguageChoice.English, "English") })
            Add(Languages, "Languages", own, new TextBlock { Text = own }, choice == Speech.Choice, () => { Speech.Choose(choice); Dispatcher.BeginInvoke(() => Retold?.Invoke()); });

        var daily = true;
        UpdateScreen.Connect(new UpdateSource(Invented.App, Invented.Checker(newer)) { Daily = () => daily, DailyChosen = on => daily = on });
        FeedbackScreen.Connect(Invented.Feedback(), Speech.Of("В журнале только время и названия действий. Файлов и текстов в нём нет.", "The journal has only times and names of actions, no files and no texts."));
        var title = Speech.Of("Деловой сад", "Garden");
        AboutScreen.Connect(new AboutInfo(title, Speech.Of("Показывает все общие окна, кнопки и меню на выдуманных данных.", "Shows all the shared windows, buttons and menus with invented data."), Invented.App.Version,
            Speech.Of(
                "У бабушки автора за заборчиком росли и цветы, и огурцы. Этот сад деловой: здесь все при деле, и каждый цветок показывает работу своей программы. На знаке скворечник: в нём уживаются цветы, жуки и птицы, поэтому программы семьи не обязаны быть цветами.",
                "The author’s grandmother had a little garden behind a fence, with flowers and cucumbers side by side. This garden is a busy one: everyone here has a job, and each flower shows the work of its program. On the sign is a birdhouse: flowers, beetles and birds live there together, so a program does not have to be a flower."))
        {
            Links = [(Speech.Of("Исходный код", "Source code"), new Uri("https://example.com/code")), (Speech.Of("Сообщить о проблеме", "Report a problem"), new Uri("https://example.com/issues"))],
            Network = Speech.Of("В сеть витрина не ходит. Программа здесь пишет, куда и зачем обращается.", "The gallery does not use the network. A program says here what it asks for and where."),
            Licenses = Speech.Of("Программа открытая, лицензия AGPL-3.0.", "Open source, AGPL-3.0 licence."),
        }, new BirdhouseSign());
        Sections.Items.Add(new ListBoxItem { Content = Speech.Of("Деловой сад", "Busy Garden") });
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

    private static void Add(Panel panel, string group, string name, object content, bool chosen, Action choose)
    {
        var button = new RadioButton { GroupName = group, Content = content, IsChecked = chosen };
        button.SetResourceReference(StyleProperty, "PaletteChoice");
        AutomationProperties.SetName(button, name);
        button.Checked += (_, _) => choose();
        panel.Children.Add(button);
    }
}
