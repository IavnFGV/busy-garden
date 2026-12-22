using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Palisadnik.Motion;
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

        FlowerPage.Add(panel, Speech.Of("Названия", "Names"), Speech.Of("Обычный Onest. Кнопка прячет название в домик и выпускает обратно.", "Plain Onest. The button hides the name in the house and lets it out."));
        foreach (var text in BirdhouseName.Names)
        {
            var name = new BirdhouseName(text) { Width = 380, Height = 72, Margin = new Thickness(0, 4, 8, 4) };
            Button turn = null!;
            string Next() => name.Folded ? Speech.Of("Показать название", "Show the name") : Speech.Of("Спрятать в домик", "Hide in the house");
            turn = FlowerPage.Button(Next(), () =>
            {
                name.Turn();
                turn.Content = Next();
            });
            var line = new WrapPanel();
            line.Children.Add(name);
            line.Children.Add(turn);
            panel.Children.Add(line);
        }
    }
}

/// <summary>The birdhouse and a name of the family in the common font. The name slides out of the house and back.</summary>
internal sealed class BirdhouseName : RayView
{
    internal static readonly string[] Names = ["Палисадник", "Pocket Garden"];

    private readonly string text;
    private double progress = 1, last;

    public BirdhouseName(string text)
    {
        this.text = text;
        AutomationProperties.SetName(this, text);
    }

    public bool Folded { get; private set; }

    /// <summary>To the house or back, also from the middle of the way.</summary>
    public void Turn()
    {
        if (!Moving(Now)) last = Now;
        Folded = !Folded;
        Refresh();
    }

    protected override void OnConnected() => last = Now;
    protected override void Reset() => progress = Folded ? 0 : 1;

    protected override void UpdateFrame(double now)
    {
        if (!Animations.Allowed) { Reset(); return; }
        var step = Math.Clamp(now - last, 0, .05) / Palisadnik.Motion.Data.Timings.Get("hover").Seconds;
        last = now;
        progress = Math.Clamp(progress + (Folded ? -step : step), 0, 1);
    }

    protected override bool Moving(double now) => Animations.Allowed && progress != (Folded ? 0 : 1);

    protected override void OnRender(DrawingContext canvas)
    {
        base.OnRender(canvas);
        if (Theme.Current is not { } theme || ActualHeight <= 0) return;
        var house = ActualHeight;
        Birdhouse.Draw(canvas, new Rect(0, 0, house, house), house, SceneLayer.PaletteOf(this), theme.Dark, theme.Contrast);
        if (progress <= 0) return;
        var left = house * 1.12;
        var words = new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            house * .55, (Brush)GetValue(InkBrush), VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var way = progress * progress * (3 - 2 * progress);
        canvas.PushClip(new RectangleGeometry(new Rect(left, 0, Math.Max(0, ActualWidth - left), ActualHeight)));
        canvas.PushOpacity(way);
        canvas.DrawText(words, new Point(left - words.Width * (1 - way), (ActualHeight - words.Height) / 2));
        canvas.Pop();
        canvas.Pop();
    }
}
