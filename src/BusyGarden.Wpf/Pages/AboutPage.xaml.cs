using System.Windows;
using System.Windows.Controls;
using BusyGarden.Motion.Data;
using BusyGarden.Support;

namespace BusyGarden.Wpf.Pages;

/// <param name="Purpose">What the program does, in a sentence.</param>
/// <param name="Story">The legend of the flower and how it is tied to the program: the same as in its README.</param>
public sealed record AboutInfo(string Name, string Purpose, BuildVersion Version, string Story)
{
    public IReadOnlyList<(string Text, Uri Address)> Links { get; init; } = [];

    /// <summary>What the program asks the network for, when and what it sends.</summary>
    public string Network { get; init; } = "";

    /// <summary>Libraries of the program and their licences. The line about the font is added by the page.</summary>
    public string Licenses { get; init; } = "";
}

/// <summary>«Ирис · Деловой сад» or Busy Iris, the version and why the program is called so.</summary>
public partial class AboutPage : UserControl
{
    /// <summary>The flower beside the name; the name is as large as data/type.json says for it.</summary>
    public const double SignSize = 72;

    private const string Family = "Деловой сад";

    public AboutPage()
    {
        InitializeComponent();
        Texts.Follow(this, Draw);
        IsVisibleChanged += (_, _) => { if (IsVisible) Dispatcher.InvokeAsync(() => Moves.ComeOut(NameText), System.Windows.Threading.DispatcherPriority.Loaded); };
    }

    private AboutInfo? shown;

    /// <param name="sign">The flower of the program, a view of its own for this page.</param>
    public void Connect(AboutInfo info, FrameworkElement? sign = null)
    {
        if (sign != null) (sign.Width, sign.Height) = (SignSize, SignSize);
        SignPlace.Content = sign;
        SignPlace.Visibility = sign != null ? Visibility.Visible : Visibility.Collapsed;
        PurposeText.Text = info.Purpose;
        StoryText.Text = info.Story;
        StoryTitle.Visibility = StoryText.Visibility = info.Story != "" ? Visibility.Visible : Visibility.Collapsed;
        NetworkText.Text = info.Network;
        NetworkText.Visibility = info.Network != "" ? Visibility.Visible : Visibility.Collapsed;
        LinkList.Children.Clear();
        foreach (var (text, address) in info.Links)
        {
            var link = new Button { Content = text, ToolTip = address.Host };
            link.SetResourceReference(ForegroundProperty, "AccentText");
            link.Click += (_, _) => UpdatePage.Open(address);
            LinkList.Children.Add(link);
        }
        shown = info;
        Draw();
    }

    // The words of the page itself. Those of the program come with another Connect.
    private void Draw()
    {
        if (shown is not { } info) return;
        var full = !Speech.Russian ? $"Busy {info.Name}" : info.Name == Family ? Family : $"{info.Name} · {Family}";
        var title = Speech.Russian ? info.Name : full;
        var mark = TypeScale.Current.Wordmark;
        (NameText.Text, NameText.FontFamily, NameText.FontWeight, NameText.FontSize) =
            (title, Fonts.Name, Fonts.Weight(mark.Weight), mark.Size / mark.Sign * SignSize);
        VersionText.Text = Speech.Text("garden.about.version", full, UpdatePage.Title(info.Version));
        StoryTitle.Text = Speech.Text("garden.about.why", title);
        LicenseText.Text = Speech.Text("garden.about.licences", info.Licenses).Trim();
    }
}
