using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using BusyGarden.Motion.Data;
using Palette = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Wpf;

/// <summary>
/// The choice of colors for the settings of a program. No flower owns its colors: the pair of the flower is only the first one.
/// It changes the theme by itself; the program keeps the id from Chosen and gives it to Theme.Attach next time.
/// </summary>
public sealed class PairPicker : UserControl
{
    private readonly WrapPanel choices = new();
    private readonly string group = Guid.NewGuid().ToString();

    /// <summary>The user has chosen: the id of a pair from data/colors.json.</summary>
    public event Action<string>? Chosen;

    /// <summary>Switch it off to color only a part of a window; Chosen says with what.</summary>
    public bool ChangesTheme { get; init; } = true;

    public string Selected { get; private set; }

    public PairPicker() : this(null) { }

    /// <param name="selected">Without it the pair of the theme.</param>
    public PairPicker(string? selected)
    {
        Focusable = false;
        Selected = selected ?? Theme.Current?.Pair.Id ?? Palette.Current.Pairs[0].Id;
        Content = choices;
        foreach (var pair in Palette.Current.Pairs.Where(pair => pair.Id == Selected || Theme.Current is { } theme && pair.Suits(theme.Flower)))
        {
            var button = new RadioButton { GroupName = group, IsChecked = pair.Id == Selected, Margin = new Thickness(0, 0, 4, 4), Tag = pair };
            button.SetResourceReference(StyleProperty, "PaletteChoice");
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(Dot(3));
            row.Children.Add(Dot(10));
            row.Children.Add(new TextBlock());
            button.Content = row;
            button.Checked += (_, _) => Take(pair.Id);
            choices.Children.Add(button);
        }
        Tell();
        Texts.Follow(this, Tell);
        Mark(); // Not Paint: ChangesTheme is not known yet.
        Loaded += (_, _) =>
        {
            if (Theme.Current is not { } theme) return;
            theme.Changed -= Paint;
            theme.Changed += Paint;
            Paint();
        };
        Unloaded += (_, _) => { if (Theme.Current is { } theme) theme.Changed -= Paint; };
    }

    private void Tell()
    {
        AutomationProperties.SetName(this, Speech.Text("garden.pairs.title"));
        foreach (RadioButton button in choices.Children)
        {
            var title = ((ColorPair)button.Tag).Title;
            AutomationProperties.SetName(button, title);
            ((TextBlock)((StackPanel)button.Content).Children[2]).Text = title;
        }
    }

    private void Take(string id)
    {
        if (id == Selected) return;
        Selected = id;
        if (ChangesTheme) Theme.Current?.ChoosePair(id);
        Chosen?.Invoke(id);
    }

    // Each pair shows the colors of the present theme. When the program has changed the pair itself, the mark follows.
    private void Paint()
    {
        if (ChangesTheme && Theme.Current is { } theme) Selected = theme.Pair.Id;
        Mark();
    }

    private void Mark()
    {
        foreach (RadioButton button in choices.Children)
        {
            var pair = (ColorPair)button.Tag;
            var colors = Theme.Colors(pair, Theme.Current?.Dark == true);
            var dots = ((StackPanel)button.Content).Children;
            (((Ellipse)dots[0]).Fill, ((Ellipse)dots[1]).Fill) = ((Brush)colors["Accent"], (Brush)colors["Others"]);
            button.IsChecked = pair.Id == Selected;
        }
    }

    private static Ellipse Dot(double gap) => new() { Width = 14, Height = 14, Margin = new Thickness(0, 0, gap, 0), VerticalAlignment = VerticalAlignment.Center };
}
