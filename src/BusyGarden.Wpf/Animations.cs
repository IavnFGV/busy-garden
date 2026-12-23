using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using BusyGarden.Motion.Data;
using BusyGarden.Motion;

namespace BusyGarden.Wpf;

/// <summary>Moves of whole windows and menus. The rays move by their own engine.</summary>
public static class Animations
{
    /// <summary>The choice of the user in the program; animation switched off in Windows wins.</summary>
    public static bool User { get => RayMotion.Current.User; set => RayMotion.Current.User = value; }

    static Animations()
    {
        RayMotion.Current.System = SystemParameters.ClientAreaAnimation;
        SystemParameters.StaticPropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
                RayMotion.Current.System = SystemParameters.ClientAreaAnimation;
        };
    }

    internal static void EnsureInitialized() { }

    public static bool Allowed => RayMotion.Current.Allows(RayRole.Morph);

    /// <summary>The clock of all motion, in seconds.</summary>
    public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The window shows up with a light growth.</summary>
    internal static void Appear(FrameworkElement root)
    {
        if (!Allowed) return;
        const double from = .92;
        var timing = Timings.Get("appear");
        var scale = new ScaleTransform(from, from);
        (root.RenderTransformOrigin, root.RenderTransform) = (new Point(.5, .5), scale);
        var grow = Make(from, 1, timing);
        grow.Completed += (_, _) => root.RenderTransform = Transform.Identity;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        var fade = Make(0, 1, timing);
        fade.FillBehavior = FillBehavior.Stop;
        root.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    /// <summary>Runs on the composition thread, so a busy window does not make it jerk.</summary>
    internal static Task Slide(FrameworkElement card, Vector from, Vector to, double opacity, string timing)
    {
        var time = Timings.Get(timing);
        var shift = new TranslateTransform(from.X, from.Y);
        card.RenderTransform = shift;
        var done = new TaskCompletionSource();
        var fade = Make(card.Opacity, opacity, time);
        fade.FillBehavior = FillBehavior.Stop;
        fade.Completed += (_, _) => { card.Opacity = opacity; done.TrySetResult(); };
        shift.BeginAnimation(TranslateTransform.XProperty, Make(from.X, to.X, time));
        shift.BeginAnimation(TranslateTransform.YProperty, Make(from.Y, to.Y, time));
        card.BeginAnimation(UIElement.OpacityProperty, fade);
        return done.Task;
    }

    private static DoubleAnimation Make(double from, double to, Timing timing) => new(from, to, TimeSpan.FromSeconds(timing.Seconds))
    {
        EasingFunction = timing.Ease switch
        {
            Ease.OutCubic => new CubicEase { EasingMode = EasingMode.EaseOut },
            Ease.InCubic => new CubicEase { EasingMode = EasingMode.EaseIn },
            Ease.InOutCubic => new CubicEase { EasingMode = EasingMode.EaseInOut },
            Ease.Linear => null,
            _ => throw new NotSupportedException($"{timing.Ease}"),
        },
    };
}
