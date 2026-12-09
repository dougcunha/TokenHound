using TokenHound.App.Linux.UI.Graphics;
using TokenHound.App.ViewModels;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Builds the "Providers" settings tab matching <c>Settings-Providers.png</c>.
/// </summary>
internal static class SettingsProvidersTab
{
    public static Gtk.Widget Build(SettingsViewModel viewModel)
    {

        var outer = Gtk.Box.New(Gtk.Orientation.Vertical, 10);
        outer.SetMarginTop(14);

        var heading = Gtk.Label.New("Monitored Providers");
        heading.AddCssClass("th-section-title");
        heading.SetXalign(0);
        outer.Append(heading);

        var card = Gtk.Box.New(Gtk.Orientation.Vertical, 10);
        card.AddCssClass("th-card");

        foreach (var provider in viewModel.Providers)
            card.Append(BuildProviderRow(provider));

        var scroller = Gtk.ScrolledWindow.New();
        scroller.SetVexpand(true);
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetChild(card);

        outer.Append(scroller);

        return outer;
    }

    private static Gtk.Box BuildProviderRow(ProviderToggleViewModel provider)
    {

        var row = Gtk.Box.New(Gtk.Orientation.Horizontal, 12);
        row.SetMarginTop(4);
        row.SetMarginBottom(4);

        var glyph = new ProviderGlyphWidget(
            provider.GlyphKey,
            provider.GlyphScale,
            provider.ProviderBadge,
            18.0
        );
        row.Append(glyph.Area);

        var name = Gtk.Label.New(provider.ProviderName);
        name.AddCssClass("th-section-title");
        name.SetHexpand(true);
        name.SetXalign(0);
        row.Append(name);

        var badge = Gtk.Label.New(provider.BadgeLabel);
        badge.AddCssClass("th-badge");
        badge.SetSizeRequest(92, -1);
        ApplyBadgeClass(badge, provider.BadgeState);
        row.Append(badge);

        var toggle = Gtk.CheckButton.New();
        toggle.SetActive(provider.IsMonitored);
        toggle.OnToggled += (_, _) => provider.IsMonitored = toggle.GetActive();
        row.Append(toggle);

        provider.PropertyChanged += (_, _) =>
        {
            badge.SetText(provider.BadgeLabel);
            ApplyBadgeClass(badge, provider.BadgeState);
        };

        return row;
    }

    private static void ApplyBadgeClass(Gtk.Label badge, ProviderBadgeState state)
    {

        ReadOnlySpan<string> classes =
        [
            "badge-ok",
            "badge-stale",
            "badge-needs-auth",
            "badge-rate-limited",
            "badge-access-denied",
            "badge-checking",
            "badge-disabled"
        ];

        foreach (var css in classes)
            badge.RemoveCssClass(css);

        var target = state switch
        {
            ProviderBadgeState.Ok => "badge-ok",
            ProviderBadgeState.NeedsAuth => "badge-needs-auth",
            ProviderBadgeState.RateLimited => "badge-rate-limited",
            ProviderBadgeState.AccessDenied => "badge-access-denied",
            ProviderBadgeState.Checking => "badge-checking",
            ProviderBadgeState.Disabled => "badge-disabled",
            _ => "badge-stale"
        };

        badge.AddCssClass(target);
    }
}
