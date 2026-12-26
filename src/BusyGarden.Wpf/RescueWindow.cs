using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BusyGarden.Support;
using BusyGarden.Wpf.Pages;

namespace BusyGarden.Wpf;

/// <summary>
/// After a failure, or when the copy that already runs does not answer: says so and gives the two ways out, a new version and a message to the developer.
/// It is opened by another process of the same program, started with Crash.Argument or by the user again, before anything of the program itself is loaded.
/// </summary>
public sealed class RescueWindow : BusyGardenWindow
{
    internal readonly UpdatePage Update = new();
    internal readonly FeedbackPage Letter = new();
    internal readonly RadioButton ToUpdate = new() { IsChecked = true }, ToLetter = new();
    private readonly bool hung;
    internal TextBlock Heading => title;
    private readonly TextBlock title = Text("PageText"), about = Text("BodyText");

    /// <param name="journal">The same sentence as for FeedbackPage.Connect.</param>
    /// <param name="hung">Nothing has failed here: the first copy runs and does not answer.</param>
    public RescueWindow(string name, UpdateSource source, Feedback feedback, string journal, bool hung = false)
    {
        this.hung = hung;
        (Title, Width, Height, MinWidth, MinHeight) = (name, 632, 632, 512, 572);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Sign = new FlowerSign();
        Update.Connect(source with { Report = source.Report ?? Tell });
        Letter.Connect(feedback, journal);

        var words = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        words.Children.Add(title);
        words.Children.Add(about);
        var choices = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 14) };
        foreach (var button in new[] { ToUpdate, ToLetter })
        {
            button.SetResourceReference(StyleProperty, "Choice");
            button.Checked += (_, _) => Choose();
            choices.Children.Add(button);
        }
        var body = new DockPanel { Margin = new Thickness(22, 14, 22, 18) };
        DockPanel.SetDock(words, Dock.Top);
        DockPanel.SetDock(choices, Dock.Top);
        foreach (var part in new UIElement[] { words, choices, new Grid { Children = { Update, Letter } } }) body.Children.Add(part);
        Content = body;
        Choose();
        Draw();
        Texts.Follow(this, Draw);
        Loaded += (_, _) => Update.Begin(); // Perhaps it is already repaired there.
        Closed += (_, _) => Update.Stop();
    }

    private void Draw()
    {
        (title.Text, about.Text) = hung
            ? (Speech.Text("garden.rescue.hung"), Speech.Text("garden.rescue.hung-about"))
            : (Speech.Text("garden.rescue.title"), Speech.Text("garden.rescue.about"));
        (ToUpdate.Content, ToLetter.Content) = (Speech.Text("garden.rescue.update"), Speech.Text("garden.sections.feedback"));
    }

    private void Tell(string message)
    {
        ToLetter.IsChecked = true;
        Letter.Problem(message);
    }

    private void Choose()
    {
        Update.Visibility = ToUpdate.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        Letter.Visibility = ToLetter.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private static TextBlock Text(string style)
    {
        var text = new TextBlock { Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap };
        text.SetResourceReference(StyleProperty, style);
        return text;
    }
}
