using System.ComponentModel;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Shell;

namespace Palisadnik.Wpf;

/// <summary>
/// A window of the family: a header with a place for the sign, rounded corners and a soft shadow.
/// Its look is in Themes/Styles.xaml. The shadow is inside the window and takes Shade from each side of its size.
/// </summary>
public class PalisadnikWindow : Window
{
    public const double Shade = 16;

    public static readonly DependencyProperty SignProperty = Property<object?>(nameof(Sign), null);
    public static readonly DependencyProperty HeaderContentProperty = Property<object?>(nameof(HeaderContent), null);
    public static readonly DependencyProperty CanHideProperty = Property(nameof(CanHide), false);

    private bool ending;

    public void OpenFrom(FrameworkElement element) => WindowFlight.Open(this, element);
    public void OpenFrom(Rect pixels) => WindowFlight.Open(this, pixels);
    public void OpenFrom(System.Drawing.Rectangle pixels) => OpenFrom(new Rect(pixels.X, pixels.Y, pixels.Width, pixels.Height));
    public void OpenFrom(Func<Rect?> pixels) => WindowFlight.Open(this, pixels);

    internal FrameworkElement? FlightSign => GetTemplateChild("SignPlace") as FrameworkElement;

    public PalisadnikWindow()
    {
        SetResourceReference(StyleProperty, typeof(PalisadnikWindow));
        // These cannot wait for the style: Windows makes the window with them.
        (WindowStyle, AllowsTransparency, UseLayoutRounding) = (WindowStyle.None, true, true);
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0, ResizeBorderThickness = new Thickness(Shade + 4), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0),
        });
        SourceInitialized += (_, _) => Screens.NoMaximize(this);
        WindowFrame.HideUntilDrawn(this, () =>
        {
            if (AppearOnShow && VisualChildrenCount > 0 && GetVisualChild(0) is FrameworkElement root) Animations.Appear(root);
        });
    }

    /// <summary>The flower or the icon of this window, 34 by 34, at the left of the header.</summary>
    public object? Sign { get => GetValue(SignProperty); set => SetValue(SignProperty, value); }

    /// <summary>Buttons of the program, left of the cross.</summary>
    public object? HeaderContent { get => GetValue(HeaderContentProperty); set => SetValue(HeaderContentProperty, value); }

    /// <summary>A button that minimizes the window.</summary>
    public bool CanHide { get => (bool)GetValue(CanHideProperty); set => SetValue(CanHideProperty, value); }

    public bool CloseOnEscape { get; set; } = true;

    /// <summary>The cross and Esc hide the window and the program goes on near the clock. CloseForGood closes it.</summary>
    public bool HideOnClose { get; set; }

    /// <summary>A light growth when the window opens. Switch it off when the sign flies into the window.</summary>
    public bool AppearOnShow { get; set; } = true;

    public void CloseForGood()
    {
        ending = true;
        Close();
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("PART_Header") is UIElement header)
            header.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        if (GetTemplateChild("PART_Close") is ButtonBase close) close.Click += (_, _) => Close();
        if (GetTemplateChild("PART_Hide") is ButtonBase hide) hide.Click += (_, _) => WindowState = WindowState.Minimized;
    }

    // Not the preview: an open list, a menu or a page with something to close takes Esc first.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.Escape || !CloseOnEscape) return;
        e.Handled = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && !ending && WindowFlight.InterceptClose(this)) { e.Cancel = true; return; }
        if (e.Cancel || ending || !HideOnClose) return;
        e.Cancel = true;
        Dispatcher.BeginInvoke(() =>
        {
            Hide();
            Owner?.Activate();
        });
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Owner?.Activate(); // The keyboard goes back to where it was.
    }

    private static DependencyProperty Property<T>(string name, T value) =>
        DependencyProperty.Register(name, typeof(T), typeof(PalisadnikWindow), new PropertyMetadata(value));
}
