namespace BusyGarden.Wpf;

/// <summary>
/// Remembers what Explorer has confirmed, not what it was asked for. A refusal is tried again, more and more rarely:
/// a frozen Explorer holds up every such call.
/// </summary>
/// <param name="send">Shell_NotifyIcon with one of the messages below.</param>
internal sealed class TrayShell(Func<uint, bool> send)
{
    internal const uint Add = 0, Modify = 1, Delete = 2, SetVersion = 4;
    internal static readonly TimeSpan Shortest = TimeSpan.FromSeconds(2), Longest = TimeSpan.FromSeconds(30);
    private string? shown, refused;
    private bool present, versioned;
    private DateTime again;
    private TimeSpan pause = Shortest;

    /// <summary>Null when the icon is as it should be, otherwise how long to wait before the next try.</summary>
    public TimeSpan? Update(string tip, DateTime now)
    {
        if (shown == tip) return null;
        if (refused == tip && now < again) return again - now; // A new state is tried at once.
        if (Send())
        {
            (shown, refused, pause) = (tip, null, Shortest);
            return null;
        }
        var wait = pause;
        (shown, refused, again) = (null, tip, now + wait);
        pause = pause * 2 < Longest ? pause * 2 : Longest;
        return wait;
    }

    /// <summary>The picture is new although the text is not.</summary>
    public void Repaint() => (shown, refused) = (null, null);

    /// <summary>Explorer has started again and knows nothing.</summary>
    public void Forget()
    {
        send(Delete); // The same message comes when only the size of the icons has changed.
        (shown, refused, present, versioned, pause) = (null, null, false, false, Shortest);
    }

    private bool Send()
    {
        // An answer may be lost when Explorer is slow, so the icon can be there after a refusal, or be gone.
        if (!send(present ? Modify : Add))
        {
            if (!send(present ? Add : Modify)) return false;
            versioned = false;
        }
        present = true;
        return versioned = versioned || send(SetVersion);
    }
}
