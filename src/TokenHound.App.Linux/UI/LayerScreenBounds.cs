namespace TokenHound.App.Linux.UI;

/// <summary>
/// Resolves monitor dimensions and clamped layer-shell margin limits for a GTK4 window.
/// </summary>
internal static class LayerScreenBounds
{
    private const int FALLBACK_MONITOR_WIDTH = 1920;
    private const int FALLBACK_MONITOR_HEIGHT = 1080;
    private const int FALLBACK_WINDOW_WIDTH = 212;
    private const int FALLBACK_WINDOW_HEIGHT = 76;

    public static (int MaxX, int MaxY) GetMaxMargins(Gtk.Window window)
    {

        var (monWidth, monHeight) = GetMonitorSize(window);
        var winWidth = window.GetWidth();
        var winHeight = window.GetHeight();

        if (winWidth <= 0)
            winWidth = FALLBACK_WINDOW_WIDTH;

        if (winHeight <= 0)
            winHeight = FALLBACK_WINDOW_HEIGHT;

        return (Math.Max(0, monWidth - winWidth), Math.Max(0, monHeight - winHeight));
    }

    private static (int Width, int Height) GetMonitorSize(Gtk.Window window)
    {

        var display = Gdk.Display.GetDefault();

        if (display is null)
            return (FALLBACK_MONITOR_WIDTH, FALLBACK_MONITOR_HEIGHT);

        var surface = window.GetSurface();
        var monitor = surface is not null ? display.GetMonitorAtSurface(surface) : null;

        if (monitor is null)
        {

            var monitors = display.GetMonitors();

            if (monitors.GetNItems() > 0)
                monitor = monitors.GetObject(0) as Gdk.Monitor;
        }

        if (monitor is null)
            return (FALLBACK_MONITOR_WIDTH, FALLBACK_MONITOR_HEIGHT);

        monitor.GetGeometry(out var geometry);

        return (geometry.Width, geometry.Height);
    }
}
