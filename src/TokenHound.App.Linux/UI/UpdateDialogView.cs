using TokenHound.App.ViewModels;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Builds and synchronizes GTK4 widgets for <see cref="UpdateDialog"/>.
/// </summary>
internal sealed class UpdateDialogView
{
    public UpdateDialogView(UpdateViewModel viewModel)
    {

        ArgumentNullException.ThrowIfNull(viewModel);

        Root = Gtk.Box.New(Gtk.Orientation.Vertical, 12);
        Root.SetMarginTop(20);
        Root.SetMarginBottom(20);
        Root.SetMarginStart(20);
        Root.SetMarginEnd(20);
        Root.Append(BuildHeader());

        Message = CreateWrappedLabel(13);
        Detail = CreateWrappedLabel(11, "th-muted");
        ProgressBar = BuildProgressBar();
        ReleaseLink = CreateButton("Open the release page", "th-link-button", viewModel.OpenReleaseNotes);

        (VersionCard, CurrentVersion, LatestVersion, ViewNotesLink) = BuildVersionCard(viewModel);
        (ActionsRow, SkipButton, LaterButton, UpdateNowButton, CancelButton, RetryButton, CloseButton) =
            BuildActions(viewModel);

        Root.Append(Message);
        Root.Append(Detail);
        Root.Append(ProgressBar);
        Root.Append(ReleaseLink);
        Root.Append(VersionCard);
        Root.Append(ActionsRow);
    }

    public Gtk.Box Root { get; }

    public Gtk.Label Message { get; }

    public Gtk.Label Detail { get; }

    public Gtk.ProgressBar ProgressBar { get; }

    public Gtk.Button ReleaseLink { get; }

    public Gtk.Box VersionCard { get; }

    public Gtk.Label CurrentVersion { get; }

    public Gtk.Label LatestVersion { get; }

    public Gtk.Button ViewNotesLink { get; }

    public Gtk.Box ActionsRow { get; }

    public Gtk.Button SkipButton { get; }

    public Gtk.Button LaterButton { get; }

    public Gtk.Button UpdateNowButton { get; }

    public Gtk.Button CancelButton { get; }

    public Gtk.Button RetryButton { get; }

    public Gtk.Button CloseButton { get; }

    public void Sync(UpdateViewModel vm)
    {

        Message.SetText(vm.Message);
        Detail.SetText(vm.Detail ?? string.Empty);
        Detail.SetVisible(vm.HasDetail);
        ReleaseLink.SetVisible(vm.ReleaseLinkVisible);

        VersionCard.SetVisible(vm.IsAvailable);
        CurrentVersion.SetText(vm.CurrentVersionText);
        LatestVersion.SetText(vm.LatestVersionText);
        ViewNotesLink.SetVisible(vm.HasReleaseNotes);

        ActionsRow.SetVisible(vm.IsAvailable || vm.IsDownloading || vm.IsResult);
        SkipButton.SetVisible(vm.IsAvailable);
        LaterButton.SetVisible(vm.IsAvailable);
        UpdateNowButton.SetVisible(vm.IsAvailable);
        CancelButton.SetVisible(vm.IsDownloading);
        RetryButton.SetVisible(vm.IsResult && vm.CanRetry);
        CloseButton.SetVisible(vm.IsResult);
    }

    private static Gtk.Box BuildHeader()
    {

        var header = Gtk.Box.New(Gtk.Orientation.Horizontal, 12);
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "tokenhound.png");

        if (File.Exists(logoPath))
        {

            var image = Gtk.Image.NewFromFile(logoPath);
            image.SetPixelSize(40);
            header.Append(image);
        }

        var title = Gtk.Label.New("Software Update");
        title.AddCssClass("th-dialog-title");
        title.SetXalign(0);
        header.Append(title);

        return header;
    }

    private static (Gtk.Box Card, Gtk.Label Current, Gtk.Label Latest, Gtk.Button NotesLink) BuildVersionCard(UpdateViewModel vm)
    {

        var card = Gtk.Box.New(Gtk.Orientation.Vertical, 6);
        card.AddCssClass("th-card");

        var current = AppendVersionRow(card, "Current version");
        var latest = AppendVersionRow(card, "New version");
        var notesLink = CreateButton("View release notes", "th-link-button", vm.OpenReleaseNotes);
        notesLink.SetMarginTop(4);
        card.Append(notesLink);

        return (card, current, latest, notesLink);
    }

    private static Gtk.Label AppendVersionRow(Gtk.Box card, string caption)
    {

        var row = Gtk.Box.New(Gtk.Orientation.Horizontal, 12);
        var captionLabel = Gtk.Label.New(caption);
        captionLabel.AddCssClass("th-muted");
        captionLabel.SetSizeRequest(115, -1);
        captionLabel.SetXalign(0);

        var valueLabel = Gtk.Label.New(string.Empty);
        valueLabel.SetXalign(0);
        valueLabel.SetSelectable(true);

        row.Append(captionLabel);
        row.Append(valueLabel);
        card.Append(row);

        return valueLabel;
    }

    private static (
        Gtk.Box Row,
        Gtk.Button Skip,
        Gtk.Button Later,
        Gtk.Button UpdateNow,
        Gtk.Button Cancel,
        Gtk.Button Retry,
        Gtk.Button Close) BuildActions(UpdateViewModel vm)
    {

        var row = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
        row.SetMarginTop(4);
        row.SetHalign(Gtk.Align.End);

        var skip = CreateButton("Skip this version", "th-button", () => _ = vm.SkipAsync());
        var later = CreateButton("Later", "th-button", vm.Later);
        var updateNow = CreateButton("Update now", "th-button-primary", vm.UpdateNow);
        var cancel = CreateButton("Cancel", "th-button", vm.CancelDownload);
        var retry = CreateButton("Check again", "th-button", vm.StartCheck);
        var close = CreateButton("Close", "th-button", vm.Later);

        row.Append(skip);
        row.Append(later);
        row.Append(updateNow);
        row.Append(cancel);
        row.Append(retry);
        row.Append(close);

        return (row, skip, later, updateNow, cancel, retry, close);
    }

    private static Gtk.Label CreateWrappedLabel(int sizeHint, string? cssClass = null)
    {

        var label = Gtk.Label.New(string.Empty);
        label.SetXalign(0);
        label.SetWrap(true);
        label.SetMaxWidthChars(54);

        if (cssClass is not null)
            label.AddCssClass(cssClass);
        else if (sizeHint >= 13)
            label.AddCssClass("th-section-title");

        return label;
    }

    private static Gtk.ProgressBar BuildProgressBar()
    {

        var bar = Gtk.ProgressBar.New();
        bar.AddCssClass("th-bar");
        bar.AddCssClass("thin");
        bar.AddCssClass("level-accent");
        bar.SetVisible(false);

        return bar;
    }

    private static Gtk.Button CreateButton(string label, string cssClass, Action onClick)
    {

        var button = Gtk.Button.NewWithLabel(label);
        button.AddCssClass(cssClass);
        button.SetHalign(Gtk.Align.Start);
        button.OnClicked += (_, _) => onClick();

        return button;
    }
}
