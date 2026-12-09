using TokenHound.App.Linux.Interop;
using TokenHound.Infrastructure.Configuration;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Applies orientation, layer-shell anchors, and persisted coordinates for each <see cref="HudDockMode"/>.
/// </summary>
internal static class LayerDockLayout
{
    private const int FREE_DETACH_OFFSET = 80;

    public static void UpdateOrientation(Gtk.Box ringsBox, HudDockMode mode)
    {

        var isVertical = mode is HudDockMode.LeftEdge or HudDockMode.RightEdge;
        ringsBox.SetOrientation(isVertical ? Gtk.Orientation.Vertical : Gtk.Orientation.Horizontal);
    }

    public static void ApplyAnchors(Gtk.Window window, HudDockMode mode)
    {

        GtkLayerShell.SetAnchor(window, LayerShellEdge.Left, mode != HudDockMode.RightEdge);
        GtkLayerShell.SetAnchor(window, LayerShellEdge.Right, mode == HudDockMode.RightEdge);
        GtkLayerShell.SetAnchor(window, LayerShellEdge.Top, true);
        GtkLayerShell.SetAnchor(window, LayerShellEdge.Bottom, false);
    }

    public static (int X, int Y) ResolveInitialMargins(
        Gtk.Window window,
        HudPositionSettings settings,
        HudDockMode mode)
    {

        var (maxX, maxY) = LayerScreenBounds.GetMaxMargins(window);

        if (mode == HudDockMode.Free)
        {

            var x = settings.TryGetPosition(out var left, out var top)
                ? (int)Math.Round(left)
                : maxX / 2;
            var y = settings.TryGetPosition(out _, out _)
                ? (int)Math.Round(top)
                : FREE_DETACH_OFFSET;

            return (Math.Clamp(x, 0, maxX), Math.Clamp(y, 0, maxY));
        }

        if (mode is HudDockMode.LeftEdge or HudDockMode.RightEdge)
        {

            var y = settings.EdgePosition is { } edgeY
                ? (int)Math.Round(Math.Clamp(edgeY, 0.0, 1.0) * maxY)
                : maxY / 2;

            return (0, Math.Clamp(y, 0, maxY));
        }

        if (mode == HudDockMode.TopCenter && settings.EdgePosition is { } edgeX)
            return (Math.Clamp((int)Math.Round(Math.Clamp(edgeX, 0.0, 1.0) * maxX), 0, maxX), 0);

        return mode switch
        {
            HudDockMode.TopLeft => (0, 0),
            HudDockMode.TopRight => (maxX, 0),
            _ => (maxX / 2, 0)
        };
    }

    public static void ApplyMargins(
        Gtk.Window window,
        HudDockMode mode,
        int marginX,
        int marginY)
    {

        GtkLayerShell.SetMargin(window, LayerShellEdge.Right, 0);
        GtkLayerShell.SetMargin(window, LayerShellEdge.Bottom, 0);

        var leftMargin = mode is HudDockMode.LeftEdge or HudDockMode.RightEdge ? 0 : marginX;

        GtkLayerShell.SetMargin(window, LayerShellEdge.Left, leftMargin);
        GtkLayerShell.SetMargin(window, LayerShellEdge.Top, marginY);
    }
}
