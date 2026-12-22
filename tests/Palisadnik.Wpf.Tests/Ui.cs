using System.Windows;
using System.Windows.Threading;
using Palisadnik.Wpf;

namespace Palisadnik.Wpf.Tests;

/// <summary>One thread with one Application, as in a program. Windows of the tests open far outside the screen.</summary>
internal static class Ui
{
    private static readonly Dispatcher Thread = Start();

    internal static void Run(Action action) => Thread.Invoke(action);
    internal static Task Run(Func<Task> action) => Thread.InvokeAsync(action).Task.Unwrap();

    internal static T Hidden<T>(T window) where T : Window
    {
        (window.Left, window.Top, window.WindowStartupLocation) = (-20000, 0, WindowStartupLocation.Manual);
        (window.ShowActivated, window.ShowInTaskbar) = (false, false);
        window.Show();
        window.UpdateLayout();
        return window;
    }

    internal static async Task Settle() => await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);

    private static Dispatcher Start()
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            try
            {
                Speech.Choose(LanguageChoice.Russian);
                Animations.User = false;
                Theme.Attach(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }, "daisy", "ink", ThemeChoice.Light);
                ready.SetResult(Dispatcher.CurrentDispatcher);
            }
            catch (Exception error) { ready.SetException(error); return; }
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    }
}
