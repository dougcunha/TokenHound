using TokenHound.App.Presentation;
using TokenHound.App.ViewModels;
using TokenHound.Infrastructure.Configuration;
using TokenHound.Infrastructure.Startup;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Builds the "General" settings tab covering XDG autostart, HUD dock placement, display selection, and HUD scale.
/// </summary>
internal static class SettingsGeneralTab
{
    public static Gtk.Widget Build(
        HudPlacementService placement,
        LinuxDisplayCatalog displays,
        Func<HudPlacementContext> contextFactory,
        HudSizeSettingsViewModel hudSize)
    {

        var content = Gtk.Box.New(Gtk.Orientation.Vertical, 12);
        content.SetMarginTop(14);

        content.Append(BuildStartupCard());
        content.Append(HudAppearanceCards.Size(hudSize));
        content.Append(HudAppearanceCards.Backdrop());
        content.Append(BuildPlacementCard(placement, displays, contextFactory));

        var scroller = Gtk.ScrolledWindow.New();
        scroller.SetVexpand(true);
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetChild(content);

        return scroller;
    }

    private static Gtk.Box BuildStartupCard()
    {

        var card = Gtk.Box.New(Gtk.Orientation.Vertical, 8);
        card.AddCssClass("th-card");

        var title = Gtk.Label.New("Startup");
        title.AddCssClass("th-section-title");
        title.SetXalign(0);
        card.Append(title);

        var startupService = PlatformStartupLaunchService.CreateDefault();
        var check = Gtk.CheckButton.NewWithLabel("Start TokenHound on login (XDG Autostart)");
        check.SetActive(startupService.IsEnabled());
        check.OnToggled += (_, _) =>
        {

            if (check.GetActive())
            {

                if (ResolveLaunchExecutable() is { } exe)
                    startupService.Enable(exe);
            }
            else
            {

                startupService.Disable();
            }
        };

        card.Append(check);

        return card;
    }

    private static string? ResolveLaunchExecutable()
    {

        var launcherPath = Path.Combine(AppContext.BaseDirectory, "tokenhound");

        if (File.Exists(launcherPath))
            return launcherPath;

        return Environment.ProcessPath;
    }

    private static Gtk.Box BuildPlacementCard(
        HudPlacementService placement,
        LinuxDisplayCatalog displays,
        Func<HudPlacementContext> contextFactory)
    {

        var card = Gtk.Box.New(Gtk.Orientation.Vertical, 8);
        card.AddCssClass("th-card");

        var title = Gtk.Label.New("HUD Placement");
        title.AddCssClass("th-section-title");
        title.SetXalign(0);
        card.Append(title);

        var modesBox = Gtk.Box.New(Gtk.Orientation.Horizontal, 6);
        var modeButtons = new List<(HudDockMode Mode, Gtk.Button Button)>();

        foreach (var mode in Enum.GetValues<HudDockMode>())
        {

            var button = Gtk.Button.NewWithLabel(mode.ToString());
            button.AddCssClass("th-button");
            button.OnClicked += (_, _) => placement.SelectMode(mode, contextFactory());
            modesBox.Append(button);
            modeButtons.Add((mode, button));
        }

        void RefreshButtons()
        {

            var active = placement.Mode;

            foreach (var (mode, button) in modeButtons)
            {

                if (mode == active)
                    button.AddCssClass("active");
                else
                    button.RemoveCssClass("active");
            }
        }

        RefreshButtons();
        placement.Changed += (_, _) => RefreshButtons();

        var modeScroller = Gtk.ScrolledWindow.New();
        modeScroller.SetPolicy(Gtk.PolicyType.Automatic, Gtk.PolicyType.Never);
        modeScroller.SetChild(modesBox);
        card.Append(modeScroller);

        AppendDisplaySelector(card, placement, displays);

        return card;
    }

    private static void AppendDisplaySelector(
        Gtk.Box card,
        HudPlacementService placement,
        LinuxDisplayCatalog displays)
    {

        var displayList = displays.GetDisplays();

        if (displayList.Count <= 1)
            return;

        var label = Gtk.Label.New("Preferred Display");
        label.AddCssClass("th-muted");
        label.SetXalign(0);
        card.Append(label);

        var row = Gtk.Box.New(Gtk.Orientation.Horizontal, 6);

        var primaryButton = Gtk.Button.NewWithLabel("Primary");
        primaryButton.AddCssClass("th-button");
        primaryButton.OnClicked += (_, _) => placement.SelectDisplay(null);
        row.Append(primaryButton);

        foreach (var display in displayList)
        {

            var pref = new HudDisplayPreference
            {
                DevicePath = display.DevicePath,
                Name = display.Name
            };
            var button = Gtk.Button.NewWithLabel(display.Name);
            button.AddCssClass("th-button");
            button.OnClicked += (_, _) => placement.SelectDisplay(pref);
            row.Append(button);
        }

        card.Append(row);
    }
}
