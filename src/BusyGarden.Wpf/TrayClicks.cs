namespace BusyGarden.Wpf;

/// <summary>Tells a double click from two single ones. The first click is never held back to wait for the second.</summary>
/// <param name="within">Milliseconds between the clicks of a double one, from the settings of Windows.</param>
internal sealed class TrayClicks(long within)
{
    private long? mouse, key;

    /// <returns>True for the second click of a double one. The third starts again.</returns>
    public bool Mouse(long now)
    {
        var second = mouse is { } first && now - first <= within;
        mouse = second ? null : now;
        return second;
    }

    /// <returns>False for a repeat: Windows tells about Enter twice.</returns>
    public bool Key(long now)
    {
        var repeat = key is { } first && now - first <= within;
        key = now;
        return !repeat;
    }
}
