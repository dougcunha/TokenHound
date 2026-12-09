using TokenHound.App.ViewModels;
using TokenHound.Infrastructure.Configuration;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Builds the dark GTK4 right-click context menu for <see cref="LinuxNotchWindow"/>.
/// </summary>
internal static class NotchContextMenu
{
    public static Gtk.Popover Build(
        Gtk.Widget parent,
        HudDockMode currentMode,
        bool overlapTopBar,
        HudActionsViewModel actions,
        Action<HudDockMode> selectMode,
        Action toggleOverlap,
        Action hideNotch)
    {

        var popover = Gtk.Popover.New();
        popover.SetParent(parent);
        popover.Autohide = true;

        var menuBox = Gtk.Box.New(Gtk.Orientation.Vertical, 2);
        menuBox.AddCssClass("hud-menu-box");

        AddButton(menuBox, popover, "Refresh Now", () => _ = actions.RefreshAsync());
        AddButton(menuBox, popover, "Provider Status…", actions.ShowProviderStatus);
        menuBox.Append(Gtk.Separator.New(Gtk.Orientation.Horizontal));
        AddButton(menuBox, popover, FormatCheck(currentMode == HudDockMode.TopLeft, "Top Left"), () => selectMode(HudDockMode.TopLeft));
        AddButton(menuBox, popover, FormatCheck(currentMode == HudDockMode.TopCenter, "Top Center"), () => selectMode(HudDockMode.TopCenter));
        AddButton(menuBox, popover, FormatCheck(currentMode == HudDockMode.TopRight, "Top Right"), () => selectMode(HudDockMode.TopRight));
        AddButton(menuBox, popover, FormatCheck(currentMode == HudDockMode.LeftEdge, "Left Edge"), () => selectMode(HudDockMode.LeftEdge));
        AddButton(menuBox, popover, FormatCheck(currentMode == HudDockMode.RightEdge, "Right Edge"), () => selectMode(HudDockMode.RightEdge));
        AddButton(menuBox, popover, FormatCheck(currentMode == HudDockMode.Free, "Free"), () => selectMode(HudDockMode.Free));
        AddButton(menuBox, popover, FormatCheck(overlapTopBar, "Overlap Top Bar"), toggleOverlap);
        menuBox.Append(Gtk.Separator.New(Gtk.Orientation.Horizontal));
        AddButton(menuBox, popover, "Settings…", actions.ShowSettings);
        AddButton(menuBox, popover, "Check for Updates…", actions.CheckForUpdates);
        AddButton(menuBox, popover, "About…", actions.ShowAbout);
        AddButton(menuBox, popover, "Hide Notch", hideNotch);
        AddButton(menuBox, popover, "Exit", () => _ = actions.ShutdownAsync());

        popover.SetChild(menuBox);

        return popover;
    }

    private static string FormatCheck(bool active, string label)
        => active ? $"✓  {label}" : $"     {label}";

    private static void AddButton(
        Gtk.Box container,
        Gtk.Popover popover,
        string label,
        Action action)
    {

        var button = Gtk.Button.NewWithLabel(label);
        button.HasFrame = false;
        button.OnClicked += (_, _) =>
        {
            popover.Popdown();
            action();
        };

        container.Append(button);
    }
}
