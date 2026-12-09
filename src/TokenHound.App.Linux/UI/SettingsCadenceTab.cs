using TokenHound.App.ViewModels;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Builds the "Cadence &amp; Rate Limits" settings tab matching <c>Settings-CadenceRateLimits.png</c>.
/// </summary>
internal static class SettingsCadenceTab
{
    public static Gtk.Widget Build(CadenceSettingsViewModel cadence)
    {

        var outer = Gtk.Box.New(Gtk.Orientation.Vertical, 12);
        outer.SetMarginTop(14);

        var card = Gtk.Box.New(Gtk.Orientation.Vertical, 10);
        card.AddCssClass("th-card");

        AppendSectionHeader(card, "Polling Cadence", "Configure how frequently TokenHound checks for quota data.");
        var (activeEntry, activeError) = AppendNumberField(
            card,
            "Active Refresh Interval",
            "Used when an AI coding agent is busy (seconds, minimum 30s)",
            cadence.ActiveIntervalText
        );
        var (idleEntry, idleError) = AppendNumberField(
            card,
            "Idle Refresh Interval",
            "Used when all agent sessions are idle (seconds, minimum 30s, ≥ active)",
            cadence.IdleIntervalText
        );

        var divider = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
        divider.AddCssClass("th-divider");
        card.Append(divider);

        AppendSectionHeader(card, "Rate-Limit Resilience (HTTP 429)", "Configure backoff penalties when provider APIs throttle.");
        var (retryEntry, retryError) = AppendNumberField(
            card,
            "Minimum Retry Floor",
            "Minimum wait before retrying after HTTP 429 throttling (seconds, minimum 60s)",
            cadence.MinimumRetryFloorText
        );

        var applyErrorLabel = Gtk.Label.New(string.Empty);
        applyErrorLabel.AddCssClass("th-error-text");
        applyErrorLabel.SetXalign(0);
        applyErrorLabel.SetVisible(false);
        card.Append(applyErrorLabel);

        var scroller = Gtk.ScrolledWindow.New();
        scroller.SetVexpand(true);
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetChild(card);
        outer.Append(scroller);

        var (buttonsBox, cancelButton, applyButton, resetButton) = BuildActionBar();
        outer.Append(buttonsBox);

        WireBindings(
            cadence,
            activeEntry,
            activeError,
            idleEntry,
            idleError,
            retryEntry,
            retryError,
            applyErrorLabel,
            cancelButton,
            applyButton,
            resetButton
        );

        return outer;
    }

    private static void AppendSectionHeader(
        Gtk.Box container,
        string titleText,
        string subtitleText)
    {

        var title = Gtk.Label.New(titleText);
        title.AddCssClass("th-section-title");
        title.SetXalign(0);

        var subtitle = Gtk.Label.New(subtitleText);
        subtitle.AddCssClass("th-subtle");
        subtitle.SetXalign(0);

        container.Append(title);
        container.Append(subtitle);
    }

    private static (Gtk.Entry Entry, Gtk.Label ErrorLabel) AppendNumberField(
        Gtk.Box container,
        string labelText,
        string helperText,
        string initialValue)
    {

        var label = Gtk.Label.New(labelText);
        label.AddCssClass("th-section-title");
        label.SetXalign(0);
        label.SetMarginTop(4);

        var helper = Gtk.Label.New(helperText);
        helper.AddCssClass("th-subtle");
        helper.SetXalign(0);

        var entry = Gtk.Entry.New();
        entry.AddCssClass("th-entry");
        entry.SetText(initialValue);

        var error = Gtk.Label.New(string.Empty);
        error.AddCssClass("th-error-text");
        error.SetXalign(0);
        error.SetVisible(false);

        container.Append(label);
        container.Append(helper);
        container.Append(entry);
        container.Append(error);

        return (entry, error);
    }

    private static (Gtk.Box Box, Gtk.Button Cancel, Gtk.Button Apply, Gtk.Button Reset) BuildActionBar()
    {

        var box = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
        var reset = Gtk.Button.NewWithLabel("Reset to Defaults");
        reset.AddCssClass("th-button");

        var spacer = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
        spacer.SetHexpand(true);

        var cancel = Gtk.Button.NewWithLabel("Cancel");
        cancel.AddCssClass("th-button");

        var apply = Gtk.Button.NewWithLabel("Apply");
        apply.AddCssClass("th-button-primary");

        box.Append(reset);
        box.Append(spacer);
        box.Append(cancel);
        box.Append(apply);

        return (box, cancel, apply, reset);
    }

    private static void WireBindings(
        CadenceSettingsViewModel cadence,
        Gtk.Entry activeEntry,
        Gtk.Label activeError,
        Gtk.Entry idleEntry,
        Gtk.Label idleError,
        Gtk.Entry retryEntry,
        Gtk.Label retryError,
        Gtk.Label applyErrorLabel,
        Gtk.Button cancelButton,
        Gtk.Button applyButton,
        Gtk.Button resetButton)
    {

        var syncing = false;

        void SyncUi()
        {
            syncing = true;

            if (!string.Equals(activeEntry.GetText(), cadence.ActiveIntervalText, StringComparison.Ordinal))
                activeEntry.SetText(cadence.ActiveIntervalText);

            if (!string.Equals(idleEntry.GetText(), cadence.IdleIntervalText, StringComparison.Ordinal))
                idleEntry.SetText(cadence.IdleIntervalText);

            if (!string.Equals(retryEntry.GetText(), cadence.MinimumRetryFloorText, StringComparison.Ordinal))
                retryEntry.SetText(cadence.MinimumRetryFloorText);

            UpdateError(activeError, cadence.ActiveIntervalError);
            UpdateError(idleError, cadence.IdleIntervalError);
            UpdateError(retryError, cadence.RetryFloorError);
            UpdateError(applyErrorLabel, cadence.ApplyError);

            applyButton.SetSensitive(cadence.CanApply);
            cancelButton.SetSensitive(cadence.IsDirty);
            syncing = false;
        }

        activeEntry.OnChanged += (_, _) => { if (!syncing) cadence.ActiveIntervalText = activeEntry.GetText(); };
        idleEntry.OnChanged += (_, _) => { if (!syncing) cadence.IdleIntervalText = idleEntry.GetText(); };
        retryEntry.OnChanged += (_, _) => { if (!syncing) cadence.MinimumRetryFloorText = retryEntry.GetText(); };

        resetButton.OnClicked += (_, _) => cadence.ResetToDefaults();
        cancelButton.OnClicked += (_, _) => cadence.Discard();
        applyButton.OnClicked += (_, _) => cadence.Apply();

        cadence.PropertyChanged += (_, _) => SyncUi();
        SyncUi();
    }

    private static void UpdateError(Gtk.Label label, string? message)
    {

        var hasError = !string.IsNullOrWhiteSpace(message);
        label.SetText(message ?? string.Empty);
        label.SetVisible(hasError);
    }
}
