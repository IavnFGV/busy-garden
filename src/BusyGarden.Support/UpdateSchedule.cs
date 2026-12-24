namespace BusyGarden.Support;

/// <summary>
/// Looks for a new version by itself: soon after the start and then once a day while the program works.
/// Says nothing of a failure and tries again in an hour. Everything happens on the thread that called Start.
/// </summary>
public sealed class UpdateSchedule(UpdateChecker checker, Func<bool> allowed) : IDisposable
{
    public static readonly TimeSpan Every = TimeSpan.FromDays(1);
    private static readonly TimeSpan First = TimeSpan.FromSeconds(10), Look = TimeSpan.FromHours(1);

    private Timer? timer;
    private DateTimeOffset? last;

    /// <summary>The answer has come, State of the checker says which.</summary>
    public event Action? Checked;

    public void Start()
    {
        var home = SynchronizationContext.Current;
        // By the clock and not one timer for a day: the computer may have slept.
        timer ??= new Timer(_ =>
        {
            if (home == null) _ = TickAsync(DateTimeOffset.UtcNow);
            else home.Post(_ => _ = TickAsync(DateTimeOffset.UtcNow), null);
        }, null, First, Look);
    }

    internal async Task TickAsync(DateTimeOffset now)
    {
        // A version already found stays: a failed answer must not take its dot away.
        if (!allowed() || checker.State is UpdateState.Checking or UpdateState.Available) return;
        if (last is { } before && now >= before && now - before < Every) return;
        await checker.CheckAsync();
        if (checker.State == UpdateState.Failed) return;
        last = now;
        Checked?.Invoke();
    }

    public void Dispose() => timer?.Dispose();
}
