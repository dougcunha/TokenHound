using System.Collections.Specialized;
using TokenHound.App.Presentation;
using TokenHound.App.ViewModels;
using TokenHound.Infrastructure.Engine;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Modeless GTK4 provider status window matching the Windows <c>ProviderStatus.png</c> grouped layout.
/// </summary>
internal sealed class ProviderStatusDialog
{
    private const int GRID_COLUMNS = 3;

    private readonly Gtk.Application _application;
    private readonly UsageStore _usageStore;
    private readonly Action<Action> _dispatch;
    private Gtk.Window? _window;
    private ProviderStatusViewModel? _viewModel;
    private Gtk.Box? _contentBox;

    public ProviderStatusDialog(
        Gtk.Application application,
        UsageStore usageStore,
        Action<Action> dispatch)
    {

        _application = application;
        _usageStore = usageStore;
        _dispatch = dispatch;
    }

    public void Show()
    {

        if (_window is not null)
        {

            _window.Present();

            return;
        }

        _viewModel = new ProviderStatusViewModel(_usageStore, _dispatch);
        _viewModel.Groups.CollectionChanged += OnGroupsChanged;

        _window = Gtk.Window.New();
        _window.SetApplication(_application);
        _window.Title = "Provider Status";
        _window.AddCssClass("hud-status");
        var scale = HudScale.Current.Factor;
        _window.SetDefaultSize((int)Math.Round(840 * scale), (int)Math.Round(560 * scale));
        _window.AddCssClass("th-dialog");

        var root = Gtk.Box.New(Gtk.Orientation.Vertical, 12);
        root.SetMarginTop(16);
        root.SetMarginBottom(16);
        root.SetMarginStart(20);
        root.SetMarginEnd(20);

        root.Append(BuildHeader());

        _contentBox = Gtk.Box.New(Gtk.Orientation.Vertical, 18);

        var scroller = Gtk.ScrolledWindow.New();
        scroller.SetVexpand(true);
        scroller.SetChild(_contentBox);
        root.Append(scroller);

        _window.SetChild(root);
        _window.OnCloseRequest += OnCloseRequest;

        RebuildGroups();
        _window.Present();
    }

    public void Close()
        => _window?.Close();

    private Gtk.Box BuildHeader()
    {

        var header = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
        var title = Gtk.Label.New("Provider Status");
        title.AddCssClass("th-dialog-title");
        title.SetHexpand(true);
        title.SetXalign(0);

        var refresh = Gtk.Button.NewWithLabel("Refresh Now");
        refresh.AddCssClass("th-button");
        refresh.OnClicked += (_, _) => _ = _usageStore.RefreshNowAsync();

        header.Append(title);
        header.Append(refresh);

        return header;
    }

    private void OnGroupsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RebuildGroups();

    private void RebuildGroups()
    {

        if (_contentBox is null || _viewModel is null)
            return;

        while (_contentBox.GetFirstChild() is { } child)
            _contentBox.Remove(child);

        if (_viewModel.IsEmpty)
        {

            var empty = Gtk.Label.New("No providers are currently enabled.");
            empty.AddCssClass("th-muted");
            _contentBox.Append(empty);

            return;
        }

        foreach (var group in _viewModel.Groups)
            _contentBox.Append(BuildGroupSection(group));
    }

    private static Gtk.Box BuildGroupSection(ProviderStatusGroup group)
    {

        var section = Gtk.Box.New(Gtk.Orientation.Vertical, 8);

        var header = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
        var accent = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        accent.AddCssClass("th-accent-bar");
        accent.SetValign(Gtk.Align.Center);

        var title = Gtk.Label.New(group.FamilyName);
        title.AddCssClass("th-section-title");
        title.SetXalign(0);

        var countPill = Gtk.Label.New(group.Accounts.Count.ToString());
        countPill.AddCssClass("th-count-pill");

        header.Append(accent);
        header.Append(title);
        header.Append(countPill);
        section.Append(header);

        var divider = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
        divider.AddCssClass("th-divider");
        section.Append(divider);

        foreach (var account in group.Accounts)
        {

            section.Append(BuildAccountRow(account));

            var rowDivider = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            rowDivider.AddCssClass("th-divider");
            section.Append(rowDivider);
        }

        return section;
    }

    private static Gtk.Box BuildAccountRow(ProviderStatusAccount account)
    {

        var row = Gtk.Box.New(Gtk.Orientation.Horizontal, 16);
        row.SetMarginTop(4);
        row.SetMarginBottom(4);

        var left = Gtk.Box.New(Gtk.Orientation.Vertical, 4);
        left.SetSizeRequest((int)Math.Round(180 * HudScale.Current.Factor), -1);
        left.SetValign(Gtk.Align.Start);

        var name = Gtk.Label.New(account.DisplayName);
        name.AddCssClass("th-section-title");
        name.SetXalign(0);
        name.SetWrap(true);
        left.Append(name);

        if (!string.IsNullOrWhiteSpace(account.StatusMessage))
        {

            var status = Gtk.Label.New(account.StatusMessage);
            status.AddCssClass(account.IsBlocked ? "th-error-text" : "th-subtle");
            status.SetXalign(0);
            status.SetWrap(true);
            left.Append(status);
        }

        row.Append(left);
        row.Append(BuildColumnsGrid(account.Columns));

        return row;
    }

    private static Gtk.Grid BuildColumnsGrid(IReadOnlyList<ProviderStatusColumn> columns)
    {

        var grid = Gtk.Grid.New();
        grid.SetColumnSpacing(20);
        grid.SetRowSpacing(12);
        grid.SetColumnHomogeneous(true);
        grid.SetHexpand(true);

        for (var index = 0; index < columns.Count; index++)
        {

            var widget = BuildColumnCell(columns[index]);
            grid.Attach(
                widget,
                index % GRID_COLUMNS,
                index / GRID_COLUMNS,
                1,
                1
            );
        }

        return grid;
    }

    private static Gtk.Box BuildColumnCell(ProviderStatusColumn column)
    {

        var cell = Gtk.Box.New(Gtk.Orientation.Vertical, 4);

        var top = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
        var label = Gtk.Label.New(column.Label);
        label.AddCssClass("th-muted");
        label.SetHexpand(true);
        label.SetXalign(0);

        var value = Gtk.Label.New(column.ValueText);
        value.AddCssClass("th-section-title");
        value.SetXalign(1);

        top.Append(label);
        top.Append(value);
        cell.Append(top);

        var bar = Gtk.ProgressBar.New();
        bar.SetFraction(Math.Clamp(column.UsedFraction ?? 0.0, 0.0, 1.0));
        bar.AddCssClass("th-bar");
        bar.AddCssClass("thin");
        bar.AddCssClass(ResolveLevelClass(column.Level));
        cell.Append(bar);

        if (!string.IsNullOrWhiteSpace(column.ResetText))
        {

            var reset = Gtk.Label.New(column.ResetText);
            reset.AddCssClass("th-subtle");
            reset.SetXalign(0);
            cell.Append(reset);
        }

        return cell;
    }

    private static string ResolveLevelClass(UsageLevel level)
        => level switch
        {
            UsageLevel.Orange => "level-critical",
            UsageLevel.Yellow => "level-warning",
            _ => "level-normal"
        };

    private bool OnCloseRequest(Gtk.Window sender, EventArgs args)
    {

        if (_viewModel is not null)
        {

            _viewModel.Groups.CollectionChanged -= OnGroupsChanged;
            _viewModel.Dispose();
            _viewModel = null;
        }

        _contentBox = null;
        _window = null;

        return false;
    }
}
