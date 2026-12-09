using System.Globalization;
using TokenHound.App.UI.Placement;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Enumerates active GDK monitors on Wayland/X11 into TokenHound <see cref="DisplayInfo"/> records.
/// </summary>
internal sealed class LinuxDisplayCatalog
{
    public IReadOnlyList<DisplayInfo> GetDisplays()
    {

        var display = Gdk.Display.GetDefault();

        if (display is null)
            return [];

        var monitors = display.GetMonitors();
        var count = monitors.GetNItems();
        var result = new List<DisplayInfo>((int)count);

        for (uint index = 0; index < count; index++)
        {

            if (monitors.GetObject(index) is not Gdk.Monitor monitor)
                continue;

            result.Add(CreateDisplayInfo(monitor, index));
        }

        return result;
    }

    public Gdk.Monitor? FindMonitor(string? displayId)
    {

        var display = Gdk.Display.GetDefault();

        if (display is null)
            return null;

        var monitors = display.GetMonitors();
        var count = monitors.GetNItems();

        if (count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(displayId))
        {

            for (uint index = 0; index < count; index++)
            {

                if (monitors.GetObject(index) is Gdk.Monitor candidate
                    && string.Equals(ResolveId(candidate, index), displayId, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
        }

        return monitors.GetObject(0) as Gdk.Monitor;
    }

    private static DisplayInfo CreateDisplayInfo(Gdk.Monitor monitor, uint index)
    {

        monitor.GetGeometry(out var geometry);

        var scale = Math.Max(1.0, monitor.GetScaleFactor());
        var width = (int)Math.Round(geometry.Width * scale);
        var height = (int)Math.Round(geometry.Height * scale);
        var workArea = new ScreenBounds
        {
            Left = geometry.X * scale,
            Top = geometry.Y * scale,
            Width = width,
            Height = height
        };

        return new DisplayInfo
        {
            DevicePath = ResolveId(monitor, index),
            Name = ResolveName(monitor, index),
            Number = (int)index + 1,
            IsPrimary = index == 0,
            WorkArea = workArea,
            Width = width,
            Height = height
        };
    }

    private static string ResolveId(Gdk.Monitor monitor, uint index)
    {

        var connector = monitor.GetConnector();

        if (!string.IsNullOrWhiteSpace(connector))
            return connector;

        return $"monitor-{index.ToString(CultureInfo.InvariantCulture)}";
    }

    private static string ResolveName(Gdk.Monitor monitor, uint index)
    {

        var model = monitor.GetModel();
        var connector = monitor.GetConnector();

        if (!string.IsNullOrWhiteSpace(model) && !string.IsNullOrWhiteSpace(connector))
            return $"{model} ({connector})";

        if (!string.IsNullOrWhiteSpace(model))
            return model;

        if (!string.IsNullOrWhiteSpace(connector))
            return connector;

        return $"Display {(index + 1).ToString(CultureInfo.InvariantCulture)}";
    }
}
