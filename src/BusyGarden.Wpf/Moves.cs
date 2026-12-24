using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>
/// Small moves of the windows by the common tables: pages PG, ticks CK, the frame of a choice CH, words ST, the dot of a new version DT, a screenshot SH, the name NM.
/// Styles and pages of the library use them by themselves; a program marks only its own panel of pages, words and dots.
/// Every move goes from what is seen now. Without animation the end is there at once.
/// </summary>
public static class Moves
{
    private const double Rise = 8, Small = .6;

    /// <summary>The time of the row this event starts.</summary>
    internal static Timing Of(string hero, string name) => Timings.Get(Name(hero, name));

    internal static IEasingFunction EaseOf(string hero, string name) => new Named(Name(hero, name));

    private static string Name(string hero, string name) => MotionHeroes.Get(hero).Transitions.First(row => row.Event == name && row.Timing != null).Timing!;

    /// <param name="from">Null: from what is seen now.</param>
    internal static void Run(IAnimatable at, DependencyProperty property, double? from, double to, string hero, string name, Action? done = null)
    {
        if (!Animations.Allowed)
        {
            at.BeginAnimation(property, null);
            ((DependencyObject)at).SetValue(property, to);
            done?.Invoke();
            return;
        }
        var timing = Name(hero, name);
        var move = new DoubleAnimation { From = from, To = to, Duration = TimeSpan.FromSeconds(Timings.Get(timing).Seconds), EasingFunction = new Named(timing) };
        if (done != null) move.Completed += (_, _) => done();
        at.BeginAnimation(property, move);
    }

    internal sealed class Named(string timing) : IEasingFunction
    {
        public double Ease(double progress) => MotionEase.At(timing, progress);
    }

    private static DependencyProperty Attached<T>(string name, T value, PropertyChangedCallback changed) =>
        DependencyProperty.RegisterAttached(name, typeof(T), typeof(Moves), new PropertyMetadata(value, changed));

    // ---- PG

    /// <summary>True on a panel of pages: the one that becomes visible shows up and rises a little.</summary>
    public static readonly DependencyProperty PagesProperty = Attached("Pages", false, (d, e) =>
    {
        if (d is not Panel panel || !(bool)e.NewValue) return;
        panel.Loaded += (_, _) =>
        {
            foreach (FrameworkElement page in panel.Children)
            {
                page.IsVisibleChanged -= PageSeen;
                page.IsVisibleChanged += PageSeen;
            }
        };
    });
    public static bool GetPages(DependencyObject at) => (bool)at.GetValue(PagesProperty);
    public static void SetPages(DependencyObject at, bool value) => at.SetValue(PagesProperty, value);

    private static void PageSeen(object sender, DependencyPropertyChangedEventArgs e)
    {
        // The window with its first page opens as a whole.
        if (e.NewValue is true && sender is FrameworkElement { IsLoaded: true } page) Page(page);
    }

    internal static void Page(FrameworkElement page)
    {
        var shift = new TranslateTransform();
        page.RenderTransform = shift;
        Run(shift, TranslateTransform.YProperty, Rise, 0, "PG", "page.chosen", () => page.RenderTransform = Transform.Identity);
        Run(page, UIElement.OpacityProperty, 0, 1, "PG", "page.chosen", () => Free(page));
    }

    // An ended animation would go on holding the value.
    private static void Free(UIElement element)
    {
        element.BeginAnimation(UIElement.OpacityProperty, null);
        element.Opacity = 1;
    }

    // ---- CK

    /// <summary>In a template: the tick is drawn when it is True and wiped off when False.</summary>
    public static readonly DependencyProperty TickProperty = Attached<bool?>("Tick", null, (d, e) =>
    {
        var path = (Path)d;
        if (path.Data == null)
        {
            // A template gives the values in an order of its own, and the drawing may be the last of them.
            void Later(object sender, RoutedEventArgs _) { path.Loaded -= Later; if (GetTick(path) is { } now) DrawTick(path, now, still: true); }
            path.Loaded += Later;
            return;
        }
        DrawTick(path, e.NewValue is true, e.OldValue == null || !path.IsLoaded);
    });

    private static void DrawTick(Path path, bool on, bool still)
    {
        var length = Length(path.Data) / path.StrokeThickness + 1;
        path.StrokeDashArray = [length, length * 2];
        var offset = on ? 0 : length;
        path.Visibility = Visibility.Visible;
        void Ended() { if (GetTick(path) != true) path.Visibility = Visibility.Hidden; } // Round ends of nothing would leave a dot.
        if (still)
        {
            path.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
            path.StrokeDashOffset = offset;
            Ended();
        }
        else Run(path, Shape.StrokeDashOffsetProperty, null, offset, "CK", "check.clicked", Ended);
    }

    public static bool? GetTick(DependencyObject at) => (bool?)at.GetValue(TickProperty);
    public static void SetTick(DependencyObject at, bool? value) => at.SetValue(TickProperty, value);

    private static double Length(Geometry data)
    {
        var sum = 0.0;
        foreach (var figure in data.GetFlattenedPathGeometry().Figures)
        {
            var last = figure.StartPoint;
            foreach (var point in figure.Segments.SelectMany(part => part switch { PolyLineSegment many => many.Points, LineSegment one => [one.Point], _ => Enumerable.Empty<Point>() }))
            {
                sum += (point - last).Length;
                last = point;
            }
        }
        return sum;
    }

    /// <summary>In a template: the fill under the tick comes and goes with it.</summary>
    public static readonly DependencyProperty FillProperty = Attached<bool?>("Fill", null, (d, e) =>
    {
        var element = (FrameworkElement)d;
        var share = e.NewValue is true ? 1 : 0;
        if (e.OldValue != null && element.IsLoaded) Run(element, UIElement.OpacityProperty, null, share, "CK", "check.clicked");
        else element.Opacity = share;
    });
    public static bool? GetFill(DependencyObject at) => (bool?)at.GetValue(FillProperty);
    public static void SetFill(DependencyObject at, bool? value) => at.SetValue(FillProperty, value);

    // ---- CH

    private static (WeakReference<FrameworkElement> Mark, long At)? left;

    /// <summary>In a template of a RadioButton: the frame of the chosen one. It comes from the place of the one chosen before.</summary>
    public static readonly DependencyProperty FrameProperty = Attached("Frame", false, (d, e) =>
    {
        if (!(bool)e.NewValue || d is not FrameworkElement mark) return;
        ToggleButton? owner = null;
        mark.Loaded += (_, _) =>
        {
            if (owner != null || mark.TemplatedParent is not ToggleButton button) return;
            owner = button;
            button.Unchecked += (_, _) => left = (new(mark), Environment.TickCount64);
            button.Checked += (_, _) => Come(mark, button);
        };
    });
    public static bool GetFrame(DependencyObject at) => (bool)at.GetValue(FrameProperty);
    public static void SetFrame(DependencyObject at, bool value) => at.SetValue(FrameProperty, value);

    private static void Come(FrameworkElement mark, ToggleButton button)
    {
        // The old one is unchecked just before the new one is checked.
        if (left is not { } last || Environment.TickCount64 - last.At > 100 || !last.Mark.TryGetTarget(out var old) || old == mark || !button.IsVisible
            || old.TemplatedParent is not ToggleButton before || VisualTreeHelper.GetParent(before) != VisualTreeHelper.GetParent(button) || mark.ActualWidth <= 0) return;
        left = null;
        var from = old.TransformToVisual(mark).TransformBounds(new Rect(old.RenderSize)); // With the way it still had to go.
        var (move, size) = (new TranslateTransform(), new ScaleTransform());
        mark.RenderTransformOrigin = new Point();
        mark.RenderTransform = new TransformGroup { Children = { size, move } };
        const string hero = "CH", name = "choice.clicked";
        Run(move, TranslateTransform.XProperty, from.X, 0, hero, name);
        Run(move, TranslateTransform.YProperty, from.Y, 0, hero, name);
        Run(size, ScaleTransform.ScaleXProperty, from.Width / mark.ActualWidth, 1, hero, name);
        Run(size, ScaleTransform.ScaleYProperty, from.Height / mark.ActualHeight, 1, hero, name);
    }

    // ---- ST

    /// <summary>Other words in the same place show up. The same words stay as they are. A screen reader hears them at once.</summary>
    public static void Words(TextBlock block, string text)
    {
        if (block.Text == text) return;
        block.Say(text);
        if (block.IsVisible) Run(block, UIElement.OpacityProperty, 0, 1, "ST", "words.changed", () => Free(block));
    }

    // ---- DT

    /// <summary>The dot of a new version lights up or goes out.</summary>
    public static readonly DependencyProperty DotProperty = Attached<bool?>("Dot", null, (d, e) =>
    {
        var dot = (FrameworkElement)d;
        var on = e.NewValue is true;
        if (!dot.IsLoaded || e.OldValue == null && !on)
        {
            (dot.Opacity, dot.Visibility) = (on ? 1 : 0, on ? Visibility.Visible : Visibility.Collapsed);
            return;
        }
        if (on && dot.Visibility != Visibility.Visible) (dot.Opacity, dot.Visibility) = (0, Visibility.Visible);
        Run(dot, UIElement.OpacityProperty, null, on ? 1 : 0, "DT", on ? "version.found" : "version.none",
            () => { if (GetDot(dot) != true) dot.Visibility = Visibility.Collapsed; });
    });
    public static bool? GetDot(DependencyObject at) => (bool?)at.GetValue(DotProperty);
    public static void SetDot(DependencyObject at, bool? value) => at.SetValue(DotProperty, value);

    // ---- SH

    internal static void Added(FrameworkElement picture)
    {
        var size = new ScaleTransform();
        (picture.RenderTransformOrigin, picture.RenderTransform) = (new Point(.5, .5), size);
        Run(size, ScaleTransform.ScaleXProperty, Small, 1, "SH", "shot.added");
        Run(size, ScaleTransform.ScaleYProperty, Small, 1, "SH", "shot.added");
        Run(picture, UIElement.OpacityProperty, 0, 1, "SH", "shot.added");
    }

    internal static void Removed(FrameworkElement picture, Action gone)
    {
        picture.IsHitTestVisible = false;
        Run(picture, UIElement.OpacityProperty, null, 0, "SH", "shot.removed", gone);
    }

    // ---- NM

    /// <summary>The name comes out of the sign on its left.</summary>
    internal static void ComeOut(FrameworkElement name)
    {
        var shift = new TranslateTransform();
        name.RenderTransform = shift;
        Run(shift, TranslateTransform.XProperty, -name.ActualWidth, 0, "NM", "page.shown", () => name.RenderTransform = Transform.Identity);
        Run(name, UIElement.OpacityProperty, 0, 1, "NM", "page.shown", () => Free(name));
    }
}
