using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>The flower and the name beside it in the common font. The name slides out of the flower and back.</summary>
public class NameView : RayView
{
    private const double Gap = 1.12;
    private double progress = 1, last;

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(NameView),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
            (d, _) => AutomationProperties.SetName(d, ((NameView)d).Text)));
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    /// <summary>Only the flower stands here, the name is hidden.</summary>
    public bool Folded { get; private set; }

    /// <summary>The name comes out of the flower.</summary>
    public void Animate() => Turn(false);

    /// <summary>The name hides in the flower. In the middle of the way both go on from where they are.</summary>
    public void Fold() => Turn(true);

    private void Turn(bool folded)
    {
        if (Folded == folded) return;
        if (!Moving(Now)) last = Now;
        Folded = folded;
        Refresh();
    }

    protected override void OnConnected() => last = Now;
    protected override void Reset() => progress = Folded ? 0 : 1;

    protected override void UpdateFrame(double now)
    {
        if (!Animations.Allowed) { Reset(); return; }
        var step = Math.Clamp(now - last, 0, .05) / Timings.Get("hover").Seconds; // A late frame must not make the name jump.
        last = now;
        progress = Math.Clamp(progress + (Folded ? -step : step), 0, 1);
    }

    protected override bool Moving(double now) => Animations.Allowed && progress != (Folded ? 0 : 1);

    /// <summary>The sign at rest. Another sign than a flower draws itself here.</summary>
    protected virtual void DrawSign(DrawingContext canvas, Rect box)
    {
        if (Flower is not { } flower) return;
        if (Lantern.Of(flower) is { } lantern)
        {
            Lanterns.Sign(canvas, box, lantern, new(LanternPose.Lit), LanternColors);
            return;
        }
        box.Inflate(-box.Width * .12, -box.Height * .12); // Place for the stem, the same as in FlowerSign.
        Painter.Draw(canvas, box, RaySignShape.Of(flower, Count), Palette);
    }

    private FormattedText Words(double height)
    {
        var mark = TypeScale.Current.Wordmark;
        return new(Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(Fonts.Name, FontStyles.Normal, Fonts.Weight(mark.Weight), FontStretches.Normal),
            Math.Max(1, height * mark.Size / mark.Sign), new SolidColorBrush(ColorOf(InkBrush)), VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var height = Math.Min(availableSize.Height, TypeScale.Current.Wordmark.Size);
        return new(Math.Min(availableSize.Width, height * Gap + Words(height).Width), height);
    }

    protected override void OnRender(DrawingContext canvas)
    {
        base.OnRender(canvas);
        if (ActualHeight <= 0 || ActualWidth <= 0) return;
        // A long name in a narrow place gets smaller together with the flower and is never cut.
        var words = Words(ActualHeight);
        var height = ActualHeight * Math.Min(1, ActualWidth / (ActualHeight * Gap + words.Width));
        var top = (ActualHeight - height) / 2;
        DrawSign(canvas, new Rect(0, top, height, height));
        if (progress <= 0) return;
        if (height < ActualHeight) words = Words(height);
        var left = height * Gap;
        var way = RaySignShape.Smooth(progress);
        canvas.PushClip(new RectangleGeometry(new Rect(left, 0, Math.Max(0, ActualWidth - left), ActualHeight)));
        canvas.PushOpacity(way);
        canvas.DrawText(words, new Point(left - words.Width * (1 - way), (ActualHeight - words.Height) / 2));
        canvas.Pop();
        canvas.Pop();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new NamePeer(this);

    private sealed class NamePeer(NameView owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetNameCore() => owner.Text;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
    }
}
