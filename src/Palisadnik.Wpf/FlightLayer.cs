using System.Windows;
using System.Windows.Media;
using System.Diagnostics;
using Palisadnik.Motion.Data;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Palisadnik.Wpf.Tests")]

namespace Palisadnik.Wpf;

internal sealed class FlightLayer : Window
{
    private readonly Scene scene = new();

    internal FlightLayer()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        Focusable = false;
        IsHitTestVisible = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = scene;
        SourceInitialized += (_, _) => { Screens.NoActivate(this, true); Screens.PassThrough(this, true); };
    }

    internal void Present(Rect pixels)
    {
        Screens.Place(this, pixels);
        if (!IsVisible) Show();
        Screens.Place(this, pixels);
        UpdateLayout();
    }

    internal void Draw(Action<DrawingContext> draw, bool screenPixels = true)
    {
        if (scene.Failed) throw new InvalidOperationException("Flight drawing failed.");
        var origin = screenPixels ? scene.PointFromScreen(new Point()) : new Point();
        var scale = screenPixels ? VisualTreeHelper.GetDpi(scene) : new DpiScale(1, 1);
        scene.Paint = canvas =>
        {
            canvas.PushTransform(new TranslateTransform(origin.X, origin.Y));
            canvas.PushTransform(new ScaleTransform(1 / scale.DpiScaleX, 1 / scale.DpiScaleY));
            draw(canvas);
            canvas.Pop();
            canvas.Pop();
        };
        scene.InvalidateVisual();
    }

    internal static async Task Animate(string timing, Action<double> paint, CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        var duration = Timings.Get(timing).Seconds;
        while (!token.IsCancellationRequested && Animations.Allowed)
        {
            var progress = Math.Min(1, clock.Elapsed.TotalSeconds / duration);
            paint(progress);
            if (progress >= 1) break;
            await NextFrame();
        }
    }

    // With the screen and not with a timer: a timer of Windows is late by up to a whole frame.
    private static async Task NextFrame()
    {
        var next = new TaskCompletionSource();
        void Frame(object? sender, EventArgs e) => next.TrySetResult();
        CompositionTarget.Rendering += Frame;
        // No frames come while the screen is locked; the window must not stay hidden because of that.
        await Task.WhenAny(next.Task, Task.Delay(TimeSpan.FromMilliseconds(100)));
        CompositionTarget.Rendering -= Frame;
    }

    internal static Rect Bounds(FrameworkElement element) => new(element.PointToScreen(new Point()),
        element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight)));

    internal static Brush BrushFor(string key) => Application.Current?.TryFindResource(key) as Brush ?? Brushes.Transparent;
    internal static Color ColorFor(string key) => (BrushFor(key) as SolidColorBrush)?.Color ?? System.Windows.Media.Colors.Transparent;
    internal static (Color, Color, Color) Palette => (ColorFor("SignFirst"), ColorFor("SignSecond"), ColorFor("Hero"));

    private sealed class Scene : FrameworkElement
    {
        internal Action<DrawingContext>? Paint;
        internal bool Failed;
        protected override void OnRender(DrawingContext drawingContext)
        {
            try
            {
                var frame = new DrawingGroup();
                using (var canvas = frame.Open()) Paint?.Invoke(canvas);
                drawingContext.DrawDrawing(frame);
            }
            catch (Exception) { Failed = true; }
        }
    }
}
