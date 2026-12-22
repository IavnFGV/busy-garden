using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using Palisadnik.Motion.Data;
using Palisadnik.Support;

namespace Palisadnik.Wpf.Pages;

/// <param name="Purpose">What the program does, in a sentence.</param>
/// <param name="Story">The legend of the flower and how it is tied to the program: the same as in its README.</param>
public sealed record AboutInfo(string Name, string Purpose, BuildVersion Version, string Story)
{
    public IReadOnlyList<(string Text, Uri Address)> Links { get; init; } = [];

    /// <summary>Libraries of the program and their licences. The line about the font is added by the page.</summary>
    public string Licenses { get; init; } = "";
}

/// <summary>«Имя · Палисадник», the version and why the program is called so.</summary>
public partial class AboutPage : UserControl
{
    /// <summary>The flower beside the name; the name is as large as data/type.json says for it.</summary>
    public const double SignSize = 72;

    private const string Family = "Палисадник";

    public AboutPage() => InitializeComponent();

    /// <param name="sign">The flower of the program, a view of its own for this page.</param>
    /// <param name="name">The name in letters of rays. Without it the page writes the name in the font.</param>
    public void Connect(AboutInfo info, FrameworkElement? sign = null, FrameworkElement? name = null)
    {
        if (sign != null) (sign.Width, sign.Height) = (SignSize, SignSize);
        SignPlace.Content = sign;
        SignPlace.Visibility = sign != null ? Visibility.Visible : Visibility.Collapsed;
        NamePlace.Content = name ?? Written(info.Name);
        var full = info.Name == Family ? Family : $"{info.Name} · {Family}";
        AutomationProperties.SetName(NamePlace, full);
        PurposeText.Text = info.Purpose;
        VersionText.Text = $"{full}. Версия {UpdatePage.Title(info.Version)}";
        StoryTitle.Text = $"Почему «{info.Name}»";
        StoryText.Text = info.Story;
        StoryTitle.Visibility = StoryText.Visibility = info.Story != "" ? Visibility.Visible : Visibility.Collapsed;
        LicenseText.Text = $"{info.Licenses} Шрифт Onest, лицензия SIL OFL.".Trim();
        LinkList.Children.Clear();
        foreach (var (text, address) in info.Links)
        {
            var link = new Button { Content = text, ToolTip = address.Host };
            link.SetResourceReference(ForegroundProperty, "AccentText");
            link.Click += (_, _) => UpdatePage.Open(address);
            LinkList.Children.Add(link);
        }
    }

    private static TextBlock Written(string name)
    {
        var mark = TypeScale.Current.Wordmark;
        var text = new TextBlock { FontWeight = Fonts.Weight(mark.Weight), FontFamily = Fonts.Name };
        text.Inlines.Add(new Run(name) { FontSize = mark.Size / mark.Sign * SignSize });
        return text;
    }
}
