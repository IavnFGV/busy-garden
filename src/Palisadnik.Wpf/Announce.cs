using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Palisadnik.Wpf;

/// <summary>LiveSetting alone is silent in WPF: the peer must raise the event, and only for a new text.</summary>
internal static class Announce
{
    internal static void Say(this TextBlock block, string text)
    {
        if (block.Text == text) return;
        block.Text = text;
        if (text != "")
            (UIElementAutomationPeer.FromElement(block) ?? UIElementAutomationPeer.CreatePeerForElement(block))
                ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
