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
        VersionText.Text = Speech.Text("app.version", UpdatePage.Title(Invented.App.Version));
        foreach (var (choice, name) in new[] { (ThemeChoice.System, Speech.Text("view.as-windows")), (ThemeChoice.Light, Speech.Text("view.light")), (ThemeChoice.Dark, Speech.Text("view.dark")) })
            Add(Themes, "Themes", name, new TextBlock { Text = name }, choice == theme.Choice, () => theme.Choose(choice));
        Palettes.Children.Add(new PairPicker());
        foreach (var (choice, own) in new[] { (LanguageChoice.System, Speech.Text("view.as-windows")), (LanguageChoice.Russian, "Русский"), (LanguageChoice.English, "English") })
            Add(Languages, "Languages", own, new TextBlock { Text = own }, choice == Speech.Choice, () => { Speech.Choose(choice); Dispatcher.BeginInvoke(() => Retold?.Invoke()); });

        var daily = true;
        UpdateScreen.Connect(new UpdateSource(Invented.App, Invented.Checker(newer)) { Daily = () => daily, DailyChosen = on => daily = on, Report = words => { Section = 3; FeedbackScreen.Problem(words); } });
        // An example for the programs, and of the sign of this window itself.
        var house = new BirdhouseSign { Width = 96, Height = 96 };
        UpdateScreen.Rehearsal = Example.PlayAsync;
        UpdateScreen.ProgressView = house;
        UpdateScreen.Progressed += (share, state) => house.Share = state == DownloadState.Running ? share ?? 0 : null;
        UpdateScreen.Preview();
        FeedbackScreen.Connect(Invented.Feedback(), Speech.Text("feedback.journal"));
        var title = Speech.Text("app.short-name");
        AboutScreen.Connect(new AboutInfo(title, Speech.Text("about.purpose"), Invented.App.Version,
            Speech.Text("about.story"))
        {
            Links = [(Speech.Text("about.source"), new Uri("https://example.com/code")), (Speech.Text("about.report"), new Uri("https://example.com/issues"))],
            Network = Speech.Text("about.network"),
            Licenses = Speech.Text("about.licence"),
        }, new BirdhouseSign());
        Sections.Items.Add(new ListBoxItem { Content = Speech.Text("app.name") });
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

    internal IEnumerable<FlowerPage> FlowerPages => Pages.Children.OfType<FlowerPage>();

    private void Select(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != Sections) return;
        for (var i = 0; i < Pages.Children.Count; i++) Pages.Children[i].Visibility = i == Section ? Visibility.Visible : Visibility.Collapsed;
        if (UpdateScreen.Parent == Pages.Children[Section]) UpdateScreen.Begin();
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
