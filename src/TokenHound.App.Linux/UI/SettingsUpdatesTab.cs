using TokenHound.App.ViewModels;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Builds the "Updates" settings tab matching <c>UpdatesSettingsPanel.xaml</c>.
/// </summary>
internal static class SettingsUpdatesTab
{
    public static Gtk.Widget Build(UpdateSettingsViewModel updates)
    {

        ArgumentNullException.ThrowIfNull(updates);

        var outer = Gtk.Box.New(Gtk.Orientation.Vertical, 12);
        outer.SetMarginTop(14);

        var card = Gtk.Box.New(Gtk.Orientation.Vertical, 10);
        card.AddCssClass("th-card");

        AppendHeader(card);

        var enabledCheck = Gtk.CheckButton.NewWithLabel("Check for updates automatically");
        card.Append(enabledCheck);

        var (intervalEntry, intervalError) = AppendIntervalField(card, updates.IntervalHoursText);
        var (footer, applyButton, appliedLabel, applyErrorLabel) = BuildFooter();
        card.Append(footer);

        var scroller = Gtk.ScrolledWindow.New();
        scroller.SetVexpand(true);
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetChild(card);
        outer.Append(scroller);

        WireBindings(
            updates,
            enabledCheck,
            intervalEntry,
            intervalError,
            applyButton,
            appliedLabel,
            applyErrorLabel
        );

        return outer;
    }

    private static void AppendHeader(Gtk.Box card)
    {

        var title = Gtk.Label.New("Automatic Updates");
        title.AddCssClass("th-section-title");
        title.SetXalign(0);

        var subtitle = Gtk.Label.New("TokenHound checks GitHub releases and asks before installing anything.");
        subtitle.AddCssClass("th-subtle");
        subtitle.SetXalign(0);
        subtitle.SetWrap(true);

        card.Append(title);
        card.Append(subtitle);
    }

    private static (Gtk.Entry Entry, Gtk.Label Error) AppendIntervalField(Gtk.Box card, string initialText)
    {

        var label = Gtk.Label.New("Check Interval");
        label.AddCssClass("th-section-title");
        label.SetXalign(0);
        label.SetMarginTop(4);

        var helper = Gtk.Label.New("Hours between automatic checks (0 turns periodic checks off, maximum 720)");
        helper.AddCssClass("th-subtle");
        helper.SetXalign(0);
        helper.SetWrap(true);

        var entry = Gtk.Entry.New();
        entry.AddCssClass("th-entry");
        entry.SetText(initialText);

        var error = Gtk.Label.New(string.Empty);
        error.AddCssClass("th-error-text");
        error.SetXalign(0);
        error.SetWrap(true);
        error.SetVisible(false);

        card.Append(label);
        card.Append(helper);
        card.Append(entry);
        card.Append(error);

        return (entry, error);
    }

    private static (Gtk.Box Footer, Gtk.Button Apply, Gtk.Label Applied, Gtk.Label Error) BuildFooter()
    {

        var row = Gtk.Box.New(Gtk.Orientation.Horizontal, 12);
        row.SetMarginTop(4);

        var apply = Gtk.Button.NewWithLabel("Apply");
        apply.AddCssClass("th-button");

        var applied = Gtk.Label.New("Settings applied");
        applied.AddCssClass("th-success-text");
        applied.SetVisible(false);

        var error = Gtk.Label.New(string.Empty);
        error.AddCssClass("th-error-text");
        error.SetWrap(true);
        error.SetVisible(false);

        row.Append(apply);
        row.Append(applied);
        row.Append(error);

        return (row, apply, applied, error);
    }

    private static void WireBindings(
        UpdateSettingsViewModel updates,
        Gtk.CheckButton enabledCheck,
        Gtk.Entry intervalEntry,
        Gtk.Label intervalError,
        Gtk.Button applyButton,
        Gtk.Label appliedLabel,
        Gtk.Label applyErrorLabel)
    {

        var syncing = false;

        void SyncUi()
        {
            syncing = true;

            if (enabledCheck.GetActive() != updates.IsEnabled)
                enabledCheck.SetActive(updates.IsEnabled);

            if (!string.Equals(intervalEntry.GetText(), updates.IntervalHoursText, StringComparison.Ordinal))
                intervalEntry.SetText(updates.IntervalHoursText);

            SetLabelVisibility(intervalError, updates.IntervalError);
            SetLabelVisibility(applyErrorLabel, updates.ApplyError);
            appliedLabel.SetVisible(updates.IsApplied);
            applyButton.SetSensitive(updates.CanApply);
            syncing = false;
        }

        enabledCheck.OnToggled += (_, _) => { if (!syncing) updates.IsEnabled = enabledCheck.GetActive(); };
        intervalEntry.OnChanged += (_, _) => { if (!syncing) updates.IntervalHoursText = intervalEntry.GetText(); };
        applyButton.OnClicked += (_, _) => updates.Apply();

        updates.PropertyChanged += (_, _) => SyncUi();
        SyncUi();
    }

    private static void SetLabelVisibility(Gtk.Label label, string? message)
    {

        var hasMessage = !string.IsNullOrWhiteSpace(message);
        label.SetText(message ?? string.Empty);
        label.SetVisible(hasMessage);
    }
}
