using TokenHound.App.Presentation;
using TokenHound.App.ViewModels;
using TokenHound.Core.Models;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Builds a GTK4 hover card matching the Windows <c>TooltipCard.xaml</c> layout and palette.
/// </summary>
internal static class TooltipCardWidget
{
    public static Gtk.Widget Build(ProviderRingViewModel viewModel)
    {

        var card = Gtk.Box.New(Gtk.Orientation.Vertical, 8);
        card.AddCssClass("th-tooltip-card");
        card.SetSizeRequest((int)Math.Round(270 * HudScale.Current.Factor), -1);

        card.Append(BuildHeader(viewModel));

        var separator = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
        separator.AddCssClass("th-separator");
        card.Append(separator);

        if (viewModel.Rows.Count > 0)
        {

            var rowsBox = Gtk.Box.New(Gtk.Orientation.Vertical, 10);

            foreach (var row in viewModel.Rows)
                rowsBox.Append(BuildRow(row));

            card.Append(rowsBox);
        }

        if (!string.IsNullOrWhiteSpace(viewModel.ActiveSessionText))
            card.Append(BuildSessionBox(viewModel.ActiveSessionText));

        if (!string.IsNullOrWhiteSpace(viewModel.StatusMessage))
            card.Append(BuildStatusBox(viewModel.StatusMessage, viewModel.Status));

        return card;
    }

    private static Gtk.Box BuildHeader(ProviderRingViewModel viewModel)
    {

        var header = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
        var title = Gtk.Label.New(viewModel.ProviderName);
        title.AddCssClass("th-tooltip-title");
        title.SetHexpand(true);
        title.SetXalign(0);

        var (pillText, pillClass) = ResolveStatusPill(viewModel.Status);
        var pillLabel = Gtk.Label.New(pillText);
        pillLabel.AddCssClass("th-badge");
        pillLabel.AddCssClass(pillClass);

        header.Append(title);
        header.Append(pillLabel);

        return header;
    }

    private static Gtk.Box BuildRow(ProviderUsageRow row)
    {

        var box = Gtk.Box.New(Gtk.Orientation.Vertical, 3);

        var top = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
        var label = Gtk.Label.New(row.Label);
        label.AddCssClass("th-tooltip-muted");
        label.SetHexpand(true);
        label.SetXalign(0);
        top.Append(label);

        if (row.HasReset && !string.IsNullOrWhiteSpace(row.ResetText))
        {

            var reset = Gtk.Label.New(row.ResetText);
            reset.AddCssClass("th-tooltip-muted");
            reset.SetXalign(1);
            top.Append(reset);
        }

        box.Append(top);

        if (row.HasScope && !string.IsNullOrWhiteSpace(row.ScopeText))
        {

            var scope = Gtk.Label.New(row.ScopeText);
            scope.AddCssClass("th-tooltip-subtle");
            scope.SetXalign(0);
            scope.SetWrap(true);
            box.Append(scope);
        }

        if (row.HasProgress)
            box.Append(BuildProgressBar(row));

        box.Append(BuildQuantityRow(row));

        if (row.HasProvenance && !string.IsNullOrWhiteSpace(row.ProvenanceText))
        {

            var prov = Gtk.Label.New(row.ProvenanceText);
            prov.AddCssClass("th-tooltip-subtle");
            prov.SetXalign(0);
            prov.SetWrap(true);
            box.Append(prov);
        }

        if (row.HasError && !string.IsNullOrWhiteSpace(row.ErrorText))
        {

            var errLabel = Gtk.Label.New(row.ErrorText);
            errLabel.AddCssClass("th-tooltip-error");
            errLabel.SetXalign(0);
            errLabel.SetWrap(true);
            box.Append(errLabel);
        }

        return box;
    }

    private static Gtk.Widget BuildProgressBar(ProviderUsageRow row)
    {

        var clamped = row.ClampedFraction;
        var bar = Gtk.ProgressBar.New();
        bar.SetFraction(clamped);
        bar.AddCssClass("th-bar");
        bar.AddCssClass(clamped >= 0.90 ? "level-critical" : clamped >= 0.70 ? "level-warning" : "level-normal");

        if (row.ElapsedFraction is not { } elapsed)
            return bar;

        var overlay = Gtk.Overlay.New();
        overlay.SetChild(bar);
        overlay.AddOverlay(BuildPaceMarker(elapsed));

        return overlay;
    }

    private static Gtk.DrawingArea BuildPaceMarker(double elapsed)
    {

        var marker = Gtk.DrawingArea.New();
        marker.SetCanTarget(false);
        marker.SetDrawFunc((_, context, width, height) =>
        {

            var left = Math.Clamp(Math.Round(elapsed * width) - 1, 0, Math.Max(0, width - 2));
            context.SetSourceRgb(1, 1, 1);
            context.Rectangle(
                left,
                0,
                2,
                height
            );
            context.Fill();
        });

        return marker;
    }

    private static Gtk.Box BuildQuantityRow(ProviderUsageRow row)
    {

        var qtyRow = Gtk.Box.New(Gtk.Orientation.Horizontal, 6);
        var primary = Gtk.Label.New(row.PrimaryQuantityText ?? string.Empty);
        primary.AddCssClass("th-tooltip-qty");
        primary.SetXalign(0);
        qtyRow.Append(primary);

        if (row.HasSecondaryQuantity && !string.IsNullOrWhiteSpace(row.SecondaryQuantityText))
        {

            var secondary = Gtk.Label.New(row.SecondaryQuantityText);
            secondary.AddCssClass("th-tooltip-subtle");
            secondary.SetXalign(0);
            qtyRow.Append(secondary);
        }

        return qtyRow;
    }

    private static Gtk.Label BuildSessionBox(string activeSessionText)
    {

        var label = Gtk.Label.New(activeSessionText);
        label.AddCssClass("th-session-box");
        label.SetXalign(0);
        label.SetWrap(true);

        return label;
    }

    private static Gtk.Label BuildStatusBox(string message, ProviderStatus status)
    {

        var label = Gtk.Label.New(message);
        label.AddCssClass("th-status-box");

        if (status is ProviderStatus.RateLimited or ProviderStatus.AccessDenied)
            label.AddCssClass("status-danger");
        else if (status == ProviderStatus.NeedsAuth)
            label.AddCssClass("status-warn");

        label.SetXalign(0);
        label.SetWrap(true);
        label.SetMaxWidthChars(38);

        return label;
    }

    private static (string Text, string CssClass) ResolveStatusPill(ProviderStatus status)
        => status switch
        {
            ProviderStatus.Ok => ("OK", "badge-ok"),
            ProviderStatus.Stale => ("STALE", "badge-stale"),
            ProviderStatus.NeedsAuth => ("AUTH", "badge-needs-auth"),
            ProviderStatus.RateLimited => ("LIMITED", "badge-rate-limited"),
            ProviderStatus.AccessDenied => ("DENIED", "badge-access-denied"),
            ProviderStatus.Unsupported => ("UNSUP", "badge-stale"),
            ProviderStatus.NotRunning => ("OFF", "badge-stale"),
            _ => ("OK", "badge-ok")
        };
}
