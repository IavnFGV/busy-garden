using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BusyGarden.Wpf;

namespace BusyGarden.Gallery;

/// <summary>The sign of the family and both its names.</summary>
public sealed class BirdhousePage : ScrollViewer
{
    public BirdhousePage()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Focusable = false;
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        Content = panel;
        panel.Children.Add(FlowerPage.Words(Speech.Text("app.name"), "PageText"));

        FlowerPage.Add(panel, Speech.Text("birdhouse.title"), Speech.Text("birdhouse.about"));
        panel.Children.Add(new BirdhouseSign { Width = 130, Height = 130, HorizontalAlignment = HorizontalAlignment.Left });

        FlowerPage.Add(panel, Speech.Text("names.title"), Speech.Text("names.about"));
        foreach (var text in BirdhouseName.Names)
            panel.Children.Add(FlowerPage.NameLine(new BirdhouseName { Text = text }, Speech.Text("names.hide-house")));
    }
}

/// <summary>The birdhouse and a name of the family, which hides in it.</summary>
internal sealed class BirdhouseName : NameView
{
    internal static readonly string[] Names = ["Деловой сад", "Busy Garden"];

    protected override void DrawSign(DrawingContext canvas, Rect box)
    {
        if (Theme.Current is { } theme) Birdhouse.Draw(canvas, box, box.Height, Palette, theme.Dark, theme.Contrast);
    }
}
