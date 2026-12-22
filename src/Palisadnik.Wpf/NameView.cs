using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;

namespace Palisadnik.Wpf;

public sealed class NameView : RayView
{
    private RaySignMotion? motion;
    private RayStroke[] frame = [];
    private RayStroke[] target = [];
    private RayStroke[] whole = [];
    private RayWord? word;

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(NameView),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure, (d, _) => ((NameView)d).Rebuild()));
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    private (int Letter, int Stroke)? hero;

    /// <summary>The letter and its stroke, from 0. Without it the flower says it for its own name, otherwise it is the first stroke of one line.</summary>
    public (int Letter, int Stroke)? Hero { get => hero; set { hero = value; Rebuild(); } }
    public NameView() => SizeChanged += (_, _) => Refresh();

    private void Rebuild()
    {
        AutomationProperties.SetName(this, Text);
        Reset();
        Refresh();
    }

    private static (int, int)? FirstHero(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ') continue;
            var strokes = Letters.Current.Get(text[i]).Strokes();
            for (var k = 0; k < strokes.Count; k++)
                if (strokes[k].Count == 1) return (i, k);
        }
        return null;
    }

    public void Animate()
    {
        if (Flower is not { } flower || target.Length == 0) return;
        if (motion?.Moving(Now) != true) motion = new RaySignMotion(flower, Count, Policy);
        motion.Set(target, Now);
        Refresh();
    }

    protected override void Reset()
    {
        motion = null;
        whole = [];
        word = null;
        frame = target = Flower is { } flower && !string.IsNullOrEmpty(Text)
            ? RaySignShape.Name(flower, word = Letters.Current.Word(Text, Hero ?? (flower.NameHero is { } own && Text == flower.Name ? (own[0], own[1]) : FirstHero(Text))), Count) : [];
        if (word != null) whole = word.Whole().Select(ray => new RayStroke(ray)).ToArray();
    }

    protected override void UpdateFrame(double now)
    {
        if (motion != null) frame = motion.Frame(now);
    }

    protected override bool Moving(double now) => AvailableDiameter >= TypeScale.Current.Wordmark.Smallest && motion?.Moving(now) == true;

    protected override AutomationPeer OnCreateAutomationPeer() => new NamePeer(this);

    private sealed class NamePeer(NameView owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetNameCore() => owner.Text;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var height = TypeScale.Current.Wordmark.Size;
        var width = Math.Min(availableSize.Width, height * Math.Max(1, (word?.Length ?? 2) / 2));
        return new Size(width, Math.Min(availableSize.Height, width * 2 / Math.Max(2, word?.Length ?? 2) * (1 + Tails)));
    }

    // How far the tails go below the line, in heights of a capital.
    private static double Tails => (Letters.Current.Below - Letters.Current.Base) / (Letters.Current.Base - Letters.Current.Cap + Letters.Current.Stroke);

    private double AvailableDiameter => word == null ? 0 : Math.Min(ActualHeight / (1 + Tails), ActualWidth * 2 / Math.Max(2, word.Length));

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (word == null || ActualHeight <= 0 || ActualWidth <= 0) return;
        if (AvailableDiameter < TypeScale.Current.Wordmark.Smallest)
        {
            var font = TryFindResource("TextFont") as FontFamily ?? new FontFamily("Onest");
            var text = new FormattedText(Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                Math.Min(ActualHeight, TypeScale.Current.Sizes.Text.Size), new SolidColorBrush(ColorOf(InkBrush)), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, new Point((ActualWidth - text.Width) / 2, (ActualHeight - text.Height) / 2));
            return;
        }
        var diameter = AvailableDiameter;
        Painter.Draw(dc, new Rect((ActualWidth - diameter) / 2, (ActualHeight - diameter * (1 + Tails)) / 2, diameter, diameter), Moving(Now) ? frame : whole, Palette, reach: Math.Max(1, word.Length / 2));
    }
}
