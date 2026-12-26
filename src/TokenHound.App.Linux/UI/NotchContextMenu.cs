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

        popover.OnClosed += (_, _) => popover.Unparent();
        void Add(string label, Action action)
            => AddButton(menuBox, label, CloseThen(popover, action));

        Add("Refresh", () => _ = actions.RefreshAsync());
        Add("Provider Status", actions.ShowProviderStatus);
        var positions = PositionMenu(popover, currentMode, selectMode);
        positions.Append(Gtk.Separator.New(Gtk.Orientation.Horizontal));
        AddButton(positions, FormatCheck(overlapTopBar, "Overlap Top Bar"), CloseThen(popover, toggleOverlap));
        menuBox.Append(PositionButton(positions));
        Add("Settings", actions.ShowSettings);
        Add("Check for Updates…", actions.CheckForUpdates);
        Add("About", actions.ShowAbout);
        menuBox.Append(Gtk.Separator.New(Gtk.Orientation.Horizontal));
        Add("Hide", hideNotch);
        Add("Exit", () => _ = actions.ShutdownAsync());
        popover.SetChild(menuBox);

        return popover;
    }

    private static Gtk.MenuButton PositionButton(Gtk.Box positions)
    {

        var submenu = Gtk.Popover.New();
        submenu.SetChild(positions);
        var button = Gtk.MenuButton.New();
        button.SetLabel("Position");
        button.SetDirection(Gtk.ArrowType.Right);
        button.SetPopover(submenu);

        return button;
    }

    private static Gtk.Box PositionMenu(Gtk.Popover popup, HudDockMode current, Action<HudDockMode> select)
    {

        var positions = Gtk.Box.New(Gtk.Orientation.Vertical, 2);
        positions.AddCssClass("hud-menu-box");

        void Add(HudDockMode mode, string label)
            => AddButton(positions, FormatCheck(current == mode, label), CloseThen(popup, () => select(mode)));

        Add(HudDockMode.TopLeft, "Top left");
        Add(HudDockMode.TopCenter, "Top center");
        Add(HudDockMode.TopRight, "Top right");
        Add(HudDockMode.LeftEdge, "Left edge");
        Add(HudDockMode.RightEdge, "Right edge");
        Add(HudDockMode.Free, "Free");

        return positions;
    }

    private static Action CloseThen(Gtk.Popover popup, Action action)
        => () =>
        {

            popup.Popdown();
            action();
        };

    private static string FormatCheck(bool active, string label)
        => active ? $"✓  {label}" : $"     {label}";

    private static void AddButton(Gtk.Box container, string label, Action action)
    {

        var button = Gtk.Button.NewWithLabel(label);
        button.HasFrame = false;
        button.OnClicked += (_, _) => action();
        container.Append(button);
    }
}
