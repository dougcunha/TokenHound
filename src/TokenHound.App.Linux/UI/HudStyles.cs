using TokenHound.App.Presentation;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Registers GTK4 CSS styles matching the Windows <c>DialogFoundation.xaml</c> and <c>TooltipCard.xaml</c> palette.
/// </summary>
internal static class HudStyles
{
    private const string STYLESHEET = """
        window.hud-window { background: transparent; box-shadow: none; border: none; }
        tooltip, tooltip.background { background: transparent; border: none; box-shadow: none; padding: 0; }
        popover.background > contents { background-color: #18181B; border: 1px solid #3F3F46; border-radius: 10px; padding: 4px; color: #F4F4F5; }
        .hud-menu-box button { background: transparent; color: #F4F4F5; border-radius: 6px; padding: 5px 10px; font-size: 12px; }
        .hud-menu-box button:hover { background-color: #27272A; }
        .hud-menu-box separator { background-color: #27272A; margin: 4px 6px; min-height: 1px; }
        .th-tooltip-card { background-color: #121214; border: 1px solid #27272A; border-radius: 10px; padding: 14px; color: #F4F4F5; box-shadow: 0 4px 16px rgba(0, 0, 0, 0.55); }
        .th-tooltip-title { font-size: 13px; font-weight: 600; color: #F4F4F5; }
        .th-tooltip-muted { font-size: 11px; color: #9CA3AF; }
        .th-tooltip-subtle { font-size: 10px; color: #71717A; }
        .th-tooltip-qty { font-size: 11px; font-weight: 500; color: #E4E4E7; }
        .th-tooltip-error { background-color: #2D1515; border: 1px solid #7F1D1D; border-radius: 4px; padding: 4px 6px; font-size: 10px; color: #FCA5A5; }
        .th-session-box { background-color: #18181B; border: 1px solid #27272A; border-radius: 5px; padding: 4px 8px; font-size: 10px; color: #A1A1AA; }
        .th-status-box { background-color: #18181B; border: 1px solid #27272A; border-radius: 6px; padding: 6px 8px; font-size: 11px; color: #D4D4D8; }
        .th-status-box.status-warn { background-color: #2A1B08; border-color: #78350F; color: #FDE68A; }
        .th-status-box.status-danger { background-color: #2D1515; border-color: #7F1D1D; color: #FCA5A5; }
        .th-separator { background-color: #27272A; min-height: 1px; }
        window.th-dialog { background-color: #18181B; color: #F4F4F5; }
        .th-dialog-title { font-size: 18px; font-weight: 700; color: #F4F4F5; }
        .th-section-title { font-size: 13px; font-weight: 600; color: #F4F4F5; }
        .th-muted { color: #A1A1AA; font-size: 12px; }
        .th-subtle { color: #71717A; font-size: 11px; }
        .th-card { background-color: #121214; border: 1px solid #27272A; border-radius: 10px; padding: 14px 16px; }
        .th-divider { background-color: #27272A; min-height: 1px; margin: 6px 0; }
        .th-accent-bar { background-color: #60A5FA; border-radius: 2px; min-width: 3px; min-height: 14px; }
        .th-count-pill { background-color: #27272A; color: #A1A1AA; border-radius: 10px; padding: 1px 7px; font-size: 11px; font-weight: 600; }
        .th-tab { background: transparent; color: #A1A1AA; border: none; border-bottom: 2px solid transparent; border-radius: 0; padding: 8px 14px; font-weight: 600; font-size: 13px; }
        .th-tab:hover { color: #F4F4F5; }
        .th-tab.active { color: #F4F4F5; border-bottom: 2px solid #3B82F6; }
        .th-button { background-color: #27272A; color: #F4F4F5; border: 1px solid #3F3F46; border-radius: 6px; padding: 6px 14px; font-weight: 500; font-size: 12px; }
        .th-button:hover { background-color: #3F3F46; }
        .th-button.active { background-color: #1D4ED8; border-color: #3B82F6; color: #FFFFFF; }
        .th-button-primary { background-color: #2563EB; color: #FFFFFF; border: 1px solid #3B82F6; border-radius: 6px; padding: 6px 16px; font-weight: 600; font-size: 12px; }
        .th-button-primary:hover { background-color: #3B82F6; }
        .th-entry { background-color: #18181B; color: #F4F4F5; border: 1px solid #3F3F46; border-radius: 6px; padding: 6px 10px; min-height: 30px; }
        .th-entry:focus { border-color: #3B82F6; }
        .th-error-text { color: #FCA5A5; font-size: 11px; }
        .th-success-text { color: #81C784; font-size: 12px; font-weight: 500; }
        .th-link-button { background: transparent; border: none; padding: 0; color: #60A5FA; font-size: 12px; }
        .th-link-button:hover { text-decoration: underline; color: #93C5FD; }
        .th-badge { border-radius: 10px; padding: 2px 10px; font-size: 11px; font-weight: 600; }
        .badge-ok { background-color: rgba(46, 125, 50, 0.22); color: #81C784; }
        .badge-stale { background-color: rgba(84, 110, 122, 0.22); color: #B0BEC5; }
        .badge-needs-auth { background-color: rgba(230, 81, 0, 0.22); color: #FFB74D; }
        .badge-rate-limited { background-color: rgba(245, 127, 23, 0.22); color: #FFF176; }
        .badge-access-denied { background-color: rgba(198, 40, 40, 0.22); color: #E57373; }
        .badge-checking { background-color: rgba(0, 131, 143, 0.22); color: #80DEEA; }
        .badge-disabled { background-color: rgba(255, 255, 255, 0.10); color: #757575; }
        progressbar.th-bar trough { background-color: #27272A; border-radius: 3px; min-height: 5px; }
        progressbar.th-bar progress { border-radius: 3px; min-height: 5px; }
        progressbar.th-bar.thin trough, progressbar.th-bar.thin progress { min-height: 4px; }
        progressbar.th-bar.level-normal progress { background-color: #10B981; }
        progressbar.th-bar.level-warning progress { background-color: #F59E0B; }
        progressbar.th-bar.level-critical progress { background-color: #EF4444; }
        progressbar.th-bar.level-accent progress { background-color: #3B82F6; }
        """;

    public static void Apply()
    {

        var display = Gdk.Display.GetDefault();

        if (display is null)
            return;

        var provider = Gtk.CssProvider.New();
        void Refresh()
        {

            var scale = HudScale.Current.Factor;
            var sizes = $$"""
                .th-tooltip-card .th-tooltip-subtle, .th-tooltip-card .th-tooltip-error,
                .th-tooltip-card .th-session-box { font-size: {{Math.Round(10 * scale)}}px; }
                .th-tooltip-card .th-tooltip-muted, .th-tooltip-card .th-tooltip-qty,
                .th-tooltip-card .th-status-box, .th-tooltip-card .th-badge,
                .hud-status .th-subtle, .hud-status .th-count-pill { font-size: {{Math.Round(11 * scale)}}px; }
                .hud-status .th-muted, .hud-status .th-button { font-size: {{Math.Round(12 * scale)}}px; }
                .th-tooltip-card .th-tooltip-title, .hud-status .th-section-title { font-size: {{Math.Round(13 * scale)}}px; }
                .hud-status .th-dialog-title { font-size: {{Math.Round(18 * scale)}}px; }
                """;
            provider.LoadFromData(STYLESHEET + "\n" + sizes, -1);
        }

        Refresh();
        HudScale.Current.PropertyChanged += (_, _) => Refresh();
        Gtk.StyleContext.AddProviderForDisplay(
            display,
            provider,
            Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION
        );
    }
}
