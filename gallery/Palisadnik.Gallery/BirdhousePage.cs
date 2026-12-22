using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Palisadnik.Wpf;

namespace Palisadnik.Gallery;

/// <summary>The sign of the family and both its names.</summary>
public sealed class BirdhousePage : ScrollViewer
{
    public BirdhousePage()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Focusable = false;
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        Content = panel;
        panel.Children.Add(FlowerPage.Words(Speech.Of("Палисадник", "Pocket Garden"), "PageText"));

        FlowerPage.Add(panel, Speech.Of("Скворечник", "Birdhouse"), Speech.Of("Наведите мышь: жильцы оживут.", "Point at it: everybody at home comes to life."));
        panel.Children.Add(new BirdhouseSign { Width = 130, Height = 130, HorizontalAlignment = HorizontalAlignment.Left });

        FlowerPage.Add(panel, Speech.Of("Названия", "Names"), Speech.Of("Кнопка прячет название в домик и выпускает обратно.", "The button hides the name in the house and lets it out."));
        foreach (var text in BirdhouseName.Names)
            panel.Children.Add(FlowerPage.NameLine(new BirdhouseName { Text = text }, Speech.Of("Спрятать в домик", "Hide in the house")));
    }
}

/// <summary>The birdhouse and a name of the family, which hides in it.</summary>
internal sealed class BirdhouseName : NameView
{
    internal static readonly string[] Names = ["Палисадник", "Pocket Garden"];

    protected override void DrawSign(DrawingContext canvas, Rect box)
    {
        if (Theme.Current is { } theme) Birdhouse.Draw(canvas, box, box.Height, Palette, theme.Dark, theme.Contrast);
    }
}
