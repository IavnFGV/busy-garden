using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Palisadnik.Wpf;

/// <summary>The program adds its MenuItem's and opens the menu; the look comes from the styles.</summary>
public static class ContextMenus
{
    // The template of the menu keeps this much around the card for its shadow.
    private const double ShadowInset = 8;

    /// <param name="keyboard">Opened by the menu key or Shift+F10: under the element and not at the pointer.</param>
    public static ContextMenu Create(FrameworkElement target, bool keyboard = false, Point? position = null)
    {
        var anchor = keyboard ? new Point(0, target.ActualHeight) : position ?? Mouse.GetPosition(target);
        var screen = target.PointToScreen(anchor);
        var work = Screens.WorkArea(new((int)screen.X, (int)screen.Y));
        var topLeft = work is { } a ? target.PointFromScreen(new Point(a.Left, a.Top)) : new Point(double.MinValue / 4, double.MinValue / 4);
        var bottomRight = work is { } b ? target.PointFromScreen(new Point(b.Right, b.Bottom)) : new Point(double.MaxValue / 4, double.MaxValue / 4);
        return new ContextMenu
        {
            PlacementTarget = target,
            Placement = PlacementMode.Custom,
            PlacementRectangle = new Rect(anchor, new Size(0, 0)),
            CustomPopupPlacementCallback = (popup, _, _) =>
            {
                var x = MenuPlacement.Axis(anchor.X, anchor.X, popup.Width - 2 * ShadowInset, topLeft.X + ShadowInset, bottomRight.X - ShadowInset);
                var y = MenuPlacement.Axis(anchor.Y, keyboard ? 0 : anchor.Y, popup.Height - 2 * ShadowInset, topLeft.Y + ShadowInset, bottomRight.Y - ShadowInset);
                return [new CustomPopupPlacement(new Point(x - anchor.X - ShadowInset, y - anchor.Y - ShadowInset), PopupPrimaryAxis.None)];
            },
        };
    }

    /// <summary>For a button that opens a menu: at the pointer after a click, under the button after a key.</summary>
    public static ContextMenu ForButton(FrameworkElement target) => Create(target, keyboard: !target.IsMouseOver);
}
