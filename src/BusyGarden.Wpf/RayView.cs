using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

public abstract class RayView : FrameworkElement
{
    /// <summary>The size of the flower itself: a big one has more rays.</summary>
    protected virtual double Diameter => Math.Min(ActualWidth, ActualHeight);
    protected virtual int Count => Flower?.RaysFor(Diameter) ?? RayIcon.BodyCount;
    private readonly RayTicker ticker;
    private bool subscribed;
    private static readonly DependencyProperty FirstBrush = ColorProperty("FirstBrush");
    private static readonly DependencyProperty SecondBrush = ColorProperty("SecondBrush");
    private static readonly DependencyProperty HeroBrush = ColorProperty("HeroBrush");
    protected static readonly DependencyProperty InkBrush = ColorProperty("InkBrush");
    protected readonly RayPainter Painter = new();
    private LanternPainter? lanterns;

    /// <summary>For a flower that is a lantern; the others are drawn by Painter.</summary>
    private protected LanternPainter Lanterns => lanterns ??= new();
    private protected LanternPainter.Colors LanternColors => new(ColorOf(FirstBrush), ColorOf(SecondBrush), ColorOf(HeroBrush), ColorOf(InkBrush), Flower!.Lantern!);

    public static readonly DependencyProperty FlowerProperty = DependencyProperty.RegisterAttached(nameof(Flower), typeof(Flower),
        typeof(RayView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits, Changed));

    /// <summary>Another flower for everything inside. A program does not need it: it has one flower.</summary>
    public static void SetFlower(DependencyObject at, Flower? flower) => at.SetValue(FlowerProperty, flower);
    public static Flower? GetFlower(DependencyObject at) => (Flower?)at.GetValue(FlowerProperty) ?? Theme.Current?.Flower;

    /// <summary>Without a value it is the flower of the program from Theme.Attach.</summary>
    public Flower? Flower { get => (Flower?)GetValue(FlowerProperty) ?? Theme.Current?.Flower; set => SetValue(FlowerProperty, value); }

    protected static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    public bool IsAnimating => ticker.Running;
    public long Frames => ticker.Frames;
    protected RayMotion Policy => RayMotion.Current;

    protected RayView()
    {
        Animations.EnsureInitialized();
        ticker = new RayTicker(() => CompositionTarget.Rendering += RenderFrame, () => CompositionTarget.Rendering -= RenderFrame);
        SetResourceReference(FirstBrush, "SignFirst");
        SetResourceReference(SecondBrush, "SignSecond");
        SetResourceReference(HeroBrush, "Hero");
        SetResourceReference(InkBrush, "Ink");
        Loaded += (_, _) => Connect();
        Unloaded += (_, _) => Disconnect();
        IsVisibleChanged += (_, _) => { if (IsLoaded && IsVisible) Connect(); else Disconnect(); };
    }

    private static DependencyProperty ColorProperty(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(RayView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not RayView view) return;
        view.Reset();
        view.Refresh();
    }

    private void Connect()
    {
        if (subscribed || !IsVisible) return;
        subscribed = true;
        Policy.Changed += PolicyChanged;
        OnConnected();
        Refresh();
    }

    private void Disconnect()
    {
        if (!subscribed) return;
        subscribed = false;
        ticker.Want(false);
        Policy.Changed -= PolicyChanged;
        OnDisconnected();
        Reset();
    }

    private void PolicyChanged()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.InvokeAsync(PolicyChanged); return; }
        Refresh();
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        ticker.Count();
        Refresh();
    }

    protected void Refresh()
    {
        var now = Now;
        UpdateFrame(now);
        ticker.Want(subscribed && Moving(now));
        InvalidateVisual();
    }

    protected Color ColorOf(DependencyProperty property) => (GetValue(property) as SolidColorBrush)?.Color ?? System.Windows.Media.Colors.Transparent;
    internal (Color, Color, Color) Palette => (ColorOf(FirstBrush), ColorOf(SecondBrush), ColorOf(HeroBrush));
    protected virtual void OnConnected() { }
    protected virtual void OnDisconnected() { }
    protected abstract void Reset();
    protected abstract void UpdateFrame(double now);
    protected abstract bool Moving(double now);
}
