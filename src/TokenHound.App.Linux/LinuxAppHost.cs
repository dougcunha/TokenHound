using Serilog;
using TokenHound.App.HudFeed;
using TokenHound.App.Linux.UI;
using TokenHound.App.Linux.UI.Tray;
using TokenHound.App.Presentation;
using TokenHound.App.UI.Tray;
using TokenHound.App.ViewModels;
using TokenHound.Core.Policies;
using TokenHound.Infrastructure.Configuration;
using TokenHound.Infrastructure.Engine;
using TokenHound.Infrastructure.HudFeed;
using TokenHound.Infrastructure.Logging;
using TokenHound.Infrastructure.Mcp;

namespace TokenHound.App.Linux;

/// <summary>
/// Orchestrates TokenHound Linux lifecycle: logging, usage engine, MCP host, HUD feed, tray icon, and GTK4 layer-shell HUD.
/// </summary>
internal sealed class LinuxAppHost : IDisposable
{
    private readonly Gtk.Application _application;
    private readonly int _uiThreadId;
    private readonly ProviderSettingsStore _providerSettingsStore = new();
    private readonly HudSizeStore _hudSizeStore = new();
    private readonly HudPlacementService _placement = HudPlacementService.Create(new HudPositionStore());
    private readonly LinuxDisplayCatalog _displays = new();
    private readonly List<IDisposable> _disposableResources = [];
    private readonly List<IAsyncDisposable> _asyncResources = [];
    private readonly List<Task> _startupTasks = [];
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly object _sync = new();

    private UsageStore? _usageStore;
    private NotchViewModel? _notchViewModel;
    private HudActionsViewModel? _actionsViewModel;
    private LinuxNotchWindow? _notchWindow;
    private NotchVisibilityController? _visibility;
    private TrayIconHost? _trayHost;
    private ProviderStatusDialog? _providerStatusDialog;
    private SettingsDialog? _settingsDialog;
    private AboutDialog? _aboutDialog;
    private LinuxUpdateCoordinator? _updates;
    private Task? _shutdownTask;
    private bool _started;

    public LinuxAppHost(Gtk.Application application)
    {

        ArgumentNullException.ThrowIfNull(application);

        _application = application;
        _uiThreadId = Environment.CurrentManagedThreadId;
    }

    public void Start()
    {

        if (_started)
            return;

        _started = true;
        _application.Hold();

        LinuxLoggingSetup.Initialize(_hudSizeStore);
        var backdrop = new HudBackdropStore().Load();
        HudBackdropPreference.Current.IsEnabled = backdrop.IsEnabled;
        HudBackdropPreference.Current.Transparency = backdrop.TransparencyPercent;

        var archive = new UsageArchive();
        _disposableResources.Add(archive);

        var rateLimitSettings = new RateLimitSettingsStore().Load();
        var rateLimitPolicy = new RateLimitPolicy(rateLimitSettings.MinimumRetryFloor);
        var refreshSettings = new RefreshSettingsStore().Load();

        _usageStore = new UsageStore(
            autoStart: true,
            idleInterval: refreshSettings.IdleInterval,
            pollInterval: refreshSettings.ActiveInterval,
            archive: archive
        );

        LinuxProviderRegistrar.RegisterAll(
            _usageStore,
            archive,
            rateLimitPolicy,
            _disposableResources
        );
        LinuxProviderRegistrar.ApplyEnablement(_usageStore, _providerSettingsStore);

        foreach (var resource in _disposableResources.OfType<IAsyncDisposable>())
            _asyncResources.Add(resource);

        InitializePresentationAndUi(_usageStore, rateLimitPolicy);
        StartBackgroundServices(_usageStore);
    }

    /// <inheritdoc />
    public void Dispose()
        => _ = ShutdownAsync();

    private void InitializePresentationAndUi(UsageStore usageStore, RateLimitPolicy rateLimitPolicy)
    {

        _notchViewModel = new NotchViewModel(usageStore, DispatchUiAction);

        _updates = new LinuxUpdateCoordinator(_application, DispatchUiAction, ShutdownAsync);
        _disposableResources.Add(_updates);

        _providerStatusDialog = new ProviderStatusDialog(
            _application,
            usageStore,
            DispatchUiAction
        );
        _settingsDialog = new SettingsDialog(
            _application,
            usageStore,
            _providerSettingsStore,
            _hudSizeStore,
            rateLimitPolicy,
            _placement,
            _displays,
            () => _notchWindow?.CreatePlacementContext() ?? new HudPlacementContext(),
            _updates.CreateSettingsViewModel,
            DispatchUiAction
        );
        _aboutDialog = new AboutDialog(_application);

        _actionsViewModel = new HudActionsViewModel(
            usageStore.RefreshNowAsync,
            ShutdownAsync,
            () => _settingsDialog.Show(),
            () => _aboutDialog.Show(),
            () => usageStore.CurrentSnapshots.Values,
            () => _providerStatusDialog.Show()
        )
        {
            CheckForUpdatesAction = _updates.ShowDialog
        };

        _notchWindow = new LinuxNotchWindow(
            _application,
            _notchViewModel,
            _actionsViewModel,
            _placement,
            _displays
        );
        _disposableResources.Add(_notchWindow);

        _visibility = new NotchVisibilityController(
            () => DispatchUiAction(() => _notchWindow.ShowNotch()),
            () => DispatchUiAction(() => _notchWindow.HideNotch()),
            initiallyVisible: true
        );
        _notchWindow.HideRequested = _visibility.Hide;
        _notchWindow.ShowNotch();

        InitializeTray();
    }

    private void InitializeTray()
    {

        if (_actionsViewModel is null || _visibility is null)
            return;

        var trayViewModel = new TrayIconViewModel(
            _actionsViewModel,
            _visibility,
            new TrayMenuModel()
        )
        {
            CheckForUpdatesAction = _updates is null ? null : _updates.ShowDialog
        };
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "tokenhound.png");

        _trayHost = new TrayIconHost(
            new LinuxTrayIconAdapter(DispatchUiAction),
            trayViewModel,
            DispatchUiAction,
            new Uri(iconPath),
            Log.Logger
        );

        _disposableResources.Add(_trayHost);
        _trayHost.Initialize();
    }

    private void StartBackgroundServices(UsageStore usageStore)
    {

        if (_notchViewModel is not null)
        {

            var writer = new HudFeedWriter();
            var publisher = new HudFeedPublisher(
                _notchViewModel.Rings,
                writer.WriteAsync,
                DispatchUiAction,
                ApplicationInfo.Current.DisplayVersion
            );
            _asyncResources.Add(publisher);
            publisher.Start();
            Log.Information("HUD feed publishing to {HudFeedPath}", writer.FilePath);
        }

        var mcpHost = new McpServerHost(new McpMetricsReader(usageStore));
        _asyncResources.Add(mcpHost);
        _startupTasks.Add(Task.Run(() => StartMcpAsync(mcpHost, _lifetimeCts.Token), _lifetimeCts.Token));
        _startupTasks.Add(usageStore.RefreshNowAsync(_lifetimeCts.Token));
        _updates?.StartScheduler(_lifetimeCts.Token, _startupTasks, _trayHost);
    }

    private static async Task StartMcpAsync(McpServerHost host, CancellationToken cancellationToken)
    {

        try
        {

            if (!await host.StartAsync(cancellationToken).ConfigureAwait(false))
                Log.Warning("MCP metrics endpoint unavailable; continuing without it");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {

            Log.Error(ex, "MCP metrics endpoint failed to start");
        }
    }

    private Task ShutdownAsync()
    {

        lock (_sync)
        {

            _shutdownTask ??= ShutdownCoreAsync();

            return _shutdownTask;
        }
    }

    private async Task ShutdownCoreAsync()
    {

        Log.Information("Initiating TokenHound Linux shutdown...");

        _visibility?.AllowClose();
        _lifetimeCts.Cancel();

        DispatchUiAction(() =>
        {
            _updates?.CloseDialog();
            _providerStatusDialog?.Close();
            _settingsDialog?.Close();
            _aboutDialog?.Close();
            _notchViewModel?.Dispose();
        });

        await LinuxShutdownCoordinator.DrainAsync(
            _startupTasks,
            _asyncResources,
            _usageStore,
            _disposableResources,
            DispatchUiAction
        ).ConfigureAwait(false);
        _lifetimeCts.Dispose();

        Log.Information("TokenHound Linux shutdown completed.");
        Log.CloseAndFlush();

        DispatchUiAction(() =>
        {
            _application.Release();
            _application.Quit();
        });
    }

    private void DispatchUiAction(Action action)
    {

        if (Environment.CurrentManagedThreadId == _uiThreadId)
        {

            action();

            return;
        }

        GLib.Functions.IdleAdd(
            0,
            () =>
            {
                action();

                return false;
            }
        );
    }
}
