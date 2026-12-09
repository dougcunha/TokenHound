using TokenHound.App.Presentation;
using TokenHound.App.ViewModels;
using TokenHound.Core.Policies;
using TokenHound.Infrastructure.Configuration;
using TokenHound.Infrastructure.Engine;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Modeless GTK4 Settings window matching the Windows <c>Settings.png</c> tabbed shell.
/// </summary>
internal sealed class SettingsDialog
{
    private readonly Gtk.Application _application;
    private readonly UsageStore _usageStore;
    private readonly ProviderSettingsStore _providerSettingsStore;
    private readonly HudSizeStore _hudSizeStore;
    private readonly RateLimitPolicy _rateLimitPolicy;
    private readonly HudPlacementService _placement;
    private readonly LinuxDisplayCatalog _displays;
    private readonly Func<HudPlacementContext> _contextFactory;
    private readonly Func<UpdateSettingsViewModel?> _updateSettingsFactory;
    private readonly Action<Action> _dispatch;
    private Gtk.Window? _window;
    private SettingsViewModel? _viewModel;

    public SettingsDialog(
        Gtk.Application application,
        UsageStore usageStore,
        ProviderSettingsStore providerSettingsStore,
        HudSizeStore hudSizeStore,
        RateLimitPolicy rateLimitPolicy,
        HudPlacementService placement,
        LinuxDisplayCatalog displays,
        Func<HudPlacementContext> contextFactory,
        Func<UpdateSettingsViewModel?> updateSettingsFactory,
        Action<Action> dispatch)
    {

        _application = application;
        _usageStore = usageStore;
        _providerSettingsStore = providerSettingsStore;
        _hudSizeStore = hudSizeStore;
        _rateLimitPolicy = rateLimitPolicy;
        _placement = placement;
        _displays = displays;
        _contextFactory = contextFactory;
        _updateSettingsFactory = updateSettingsFactory;
        _dispatch = dispatch;
    }

    public void Show()
    {

        if (_window is not null)
        {

            _window.Present();

            return;
        }

        var cadence = new CadenceSettingsViewModel(
            _usageStore,
            new RefreshSettingsStore(),
            new RateLimitSettingsStore(),
            _rateLimitPolicy
        );
        var hudSize = HudSizeSettingsViewModel.Create(_hudSizeStore, HudScale.Current);
        var updates = _updateSettingsFactory();

        _viewModel = new SettingsViewModel(
            _usageStore,
            _providerSettingsStore.SaveAsync,
            _dispatch,
            cadence
        )
        {
            HudSize = hudSize,
            Updates = updates
        };

        _window = Gtk.Window.New();
        _window.SetApplication(_application);
        _window.Title = "Settings";
        _window.SetDefaultSize(520, 620);
        _window.AddCssClass("th-dialog");

        _window.SetChild(BuildContent(_viewModel, cadence, hudSize, updates));
        _window.OnCloseRequest += OnCloseRequest;
        _window.Present();
    }

    public void Close()
        => _window?.Close();

    private Gtk.Box BuildContent(
        SettingsViewModel viewModel,
        CadenceSettingsViewModel cadence,
        HudSizeSettingsViewModel hudSize,
        UpdateSettingsViewModel? updates)
    {

        var root = Gtk.Box.New(Gtk.Orientation.Vertical, 10);
        root.SetMarginTop(20);
        root.SetMarginBottom(16);
        root.SetMarginStart(24);
        root.SetMarginEnd(24);

        var title = Gtk.Label.New("Settings");
        title.AddCssClass("th-dialog-title");
        title.SetXalign(0);

        var subtitle = Gtk.Label.New("Manage monitored AI coding assistants, polling cadence, and rate-limit resilience.");
        subtitle.AddCssClass("th-muted");
        subtitle.SetXalign(0);
        subtitle.SetWrap(true);

        root.Append(title);
        root.Append(subtitle);

        var stack = Gtk.Stack.New();
        stack.SetVexpand(true);
        stack.AddNamed(SettingsProvidersTab.Build(viewModel), "providers");
        stack.AddNamed(SettingsCadenceTab.Build(cadence), "cadence");
        stack.AddNamed(SettingsGeneralTab.Build(_placement, _displays, _contextFactory, hudSize), "general");

        if (updates is not null)
            stack.AddNamed(SettingsUpdatesTab.Build(updates), "updates");

        root.Append(BuildTabBar(stack, updates is not null));
        root.Append(stack);
        root.Append(BuildFooter());

        return root;
    }

    private static Gtk.Box BuildTabBar(Gtk.Stack stack, bool includeUpdates)
    {

        var bar = Gtk.Box.New(Gtk.Orientation.Horizontal, 6);
        var tabs = new List<(string Name, Gtk.Button Button)>();

        void Select(string name)
        {

            stack.SetVisibleChildName(name);

            foreach (var (tabName, button) in tabs)
            {

                if (string.Equals(tabName, name, StringComparison.Ordinal))
                    button.AddCssClass("active");
                else
                    button.RemoveCssClass("active");
            }
        }

        void AddTab(string name, string label)
        {

            var btn = Gtk.Button.NewWithLabel(label);
            btn.AddCssClass("th-tab");
            btn.OnClicked += (_, _) => Select(name);
            bar.Append(btn);
            tabs.Add((name, btn));
        }

        AddTab("providers", "Providers");
        AddTab("cadence", "Cadence & Rate Limits");
        AddTab("general", "General");

        if (includeUpdates)
            AddTab("updates", "Updates");

        Select("providers");

        return bar;
    }

    private Gtk.Box BuildFooter()
    {

        var footer = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
        var spacer = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
        spacer.SetHexpand(true);

        var close = Gtk.Button.NewWithLabel("Close");
        close.AddCssClass("th-button");
        close.OnClicked += (_, _) => _window?.Close();

        footer.Append(spacer);
        footer.Append(close);

        return footer;
    }

    private bool OnCloseRequest(Gtk.Window sender, EventArgs args)
    {

        _viewModel?.Dispose();
        _viewModel = null;
        _window = null;

        return false;
    }
}
