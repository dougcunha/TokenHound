using Serilog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TokenHound.App.Presentation;
using TokenHound.App.UI.Tray;
using TokenHound.App.UI.Windows;
using TokenHound.App.ViewModels;
using TokenHound.Core.Policies;
using TokenHound.Infrastructure.Configuration;
using TokenHound.Infrastructure.Engine;
using TokenHound.Infrastructure.Logging;
using TokenHound.Infrastructure.Providers.Antigravity;
using TokenHound.Infrastructure.Providers.Claude;
using TokenHound.Infrastructure.Providers.Cline;
using TokenHound.Infrastructure.Providers.Codex;
using TokenHound.Infrastructure.Providers.Copilot;
using TokenHound.Infrastructure.Providers.Cursor;
using TokenHound.Infrastructure.Providers.OpenCode;
using TokenHound.Infrastructure.Startup;

namespace TokenHound.App;

/// <summary>
/// Main application entry point orchestrating usage store, provider adapters, and HUD window.
/// </summary>
public partial class App : Application
{
    private readonly ProviderSettingsStore _providerSettingsStore = new();
    private readonly HudSizeStore _hudSizeStore = new();
    private readonly HudBackdropStore _hudBackdropStore = new();

    private RateLimitPolicy? _rateLimitPolicy;
    private UsageStore? _usageStore;
    private DialogService? _dialogService;
    private NotchViewModel? _notchViewModel;
    private HudActionsViewModel? _actionsViewModel;
    private ApplicationLifetime? _lifetime;
    private NotchWindow? _notchWindow;
    private NotchVisibilityController? _visibility;
    private TrayIconHost? _trayHost;

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {

        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        InitializeLogging();
        ConfigureExceptionHandling();
        AcquireInstanceMutex(e.Args);

        var disposableResources = new List<IDisposable>();
        var archive = new UsageArchive();
        disposableResources.Add(archive);

        _rateLimitPolicy = InitializeRateLimits();

        _usageStore = CreateUsageStore(archive);

        RegisterProviders(
            _usageStore,
            archive,
            _rateLimitPolicy,
            disposableResources
        );
        ApplyProviderEnablement(_usageStore);
        InitializeUpdates(disposableResources);
        InitializeUi(_usageStore, disposableResources);
        ScheduleInitialRefresh();
        StartMcpServer(_usageStore);
        StartUpdateScheduler();
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {

        Log.Information("TokenHound exiting with code {ExitCode}", e.ApplicationExitCode);

        _lifetime?.Dispose();
        Log.CloseAndFlush();

        base.OnExit(e);
    }

    private static void InitializeLogging()
    {

        var settings = LogConfigurationLoader.Load();
        var appInfo = ApplicationInfo.Current;

        LoggingBootstrapper.Initialize(settings, appInfo.Name);
        LoggingBootstrapper.LogHeader(Log.Logger, appInfo.Name, appInfo.DisplayVersion);

        Log.Information("Starting TokenHound application initialization...");
    }

    private void ConfigureExceptionHandling()
    {

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnCurrentDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {

        Log.Fatal(e.Exception, "Unhandled dispatcher exception encountered");
    }

    private static void OnCurrentDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {

        if (e.ExceptionObject is Exception ex)
            Log.Fatal(ex, "Unhandled AppDomain exception encountered");
        else
            Log.Fatal("Unhandled AppDomain error: {ExceptionObject}", e.ExceptionObject);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {

        Log.Error(e.Exception, "Unobserved task exception encountered");
        e.SetObserved();
    }

    private static RateLimitPolicy InitializeRateLimits()
    {

        var rateLimitSettings = new RateLimitSettingsStore().Load();
        var rateLimitPolicy = new RateLimitPolicy(rateLimitSettings.MinimumRetryFloor);

        Log.Information(
            "Rate limit retry floor resolved: {MinimumRetryFloorSeconds}s",
            rateLimitSettings.MinimumRetryFloor.TotalSeconds
        );

        return rateLimitPolicy;
    }

    private static UsageStore CreateUsageStore(UsageArchive archive)
    {

        var settings = new RefreshSettingsStore().Load();

        Log.Information(
            "Polling cadence resolved: active {ActiveInterval}, idle {IdleInterval}",
            settings.ActiveInterval,
            settings.IdleInterval
        );

        return new UsageStore(
            autoStart: true,
            idleInterval: settings.IdleInterval,
            pollInterval: settings.ActiveInterval,
            archive: archive
        );
    }

    private static void RegisterProviders(
        UsageStore usageStore,
        UsageArchive archive,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        Log.Information("Registering provider adapters and activity monitors...");

        RegisterClaude(usageStore, rateLimitPolicy);
        RegisterAntigravity(usageStore, rateLimitPolicy, disposableResources);
        RegisterCodex(usageStore, disposableResources);
        RegisterCursor(usageStore, rateLimitPolicy, disposableResources);
        RegisterCopilot(
            usageStore,
            archive,
            rateLimitPolicy,
            disposableResources
        );
        RegisterOpenCode(usageStore, rateLimitPolicy, disposableResources);
        RegisterCline(usageStore, rateLimitPolicy, disposableResources);
    }

    private static void RegisterClaude(UsageStore usageStore, RateLimitPolicy rateLimitPolicy)
    {

        var discovery = new ClaudeProfileDiscovery();
        var profiles = discovery.DiscoverProfiles(onlyActive: true);

        if (profiles.Count == 0)
        {

            var fallbackProvider = new ClaudeOAuthProvider(rateLimitPolicy: rateLimitPolicy);
            usageStore.RegisterProvider(fallbackProvider);
            usageStore.RegisterActivityMonitor(new ClaudeSessionMonitor());

            return;
        }

        foreach (var profile in profiles)
        {

            var profileRateLimit = new RateLimitPolicy();
            var credsPath = Path.Combine(profile.DirectoryPath, ".credentials.json");
            var sessionsDir = Path.Combine(profile.DirectoryPath, "sessions");

            var provider = new ClaudeOAuthProvider(
                discovery: discovery,
                rateLimitPolicy: profileRateLimit,
                providerId: profile.ProviderId,
                credentialsFilePath: credsPath
            );

            var monitor = new ClaudeSessionMonitor(
                providerId: profile.ProviderId,
                sessionsDirectory: sessionsDir
            );

            usageStore.RegisterProvider(provider);
            usageStore.RegisterActivityMonitor(monitor);
        }
    }

    private static void RegisterAntigravity(
        UsageStore usageStore,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var transcripts = new AntigravityTranscriptReader(watchChanges: true);
        disposableResources.Add(transcripts);
        var provider = new AntigravityUsageProvider(rateLimitPolicy: rateLimitPolicy, transcriptReader: transcripts);
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new AntigravityActivityMonitor(transcriptReader: transcripts));
        disposableResources.Add(provider);
    }

    private static void RegisterCodex(UsageStore usageStore, List<IDisposable> disposableResources)
    {

        var provider = new CodexUsageProvider();
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new CodexActivityMonitor());
        disposableResources.Add(provider);
    }

    private static void RegisterCursor(
        UsageStore usageStore,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var provider = new CursorUsageProvider(rateLimitPolicy: rateLimitPolicy);
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new CursorActivityMonitor());
        disposableResources.Add(provider);
    }

    private static void RegisterCopilot(
        UsageStore usageStore,
        UsageArchive archive,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var gate = new CopilotRequestGate(archive, rateLimitPolicy: rateLimitPolicy);
        var billingClient = new CopilotBillingClient(gate: gate);
        var billingService = new CopilotBillingService(
            billingClient,
            new CopilotBillingContextResolver(billingClient),
            archive,
            gate
        );
        var provider = CreateCopilotProvider(gate, billingService);
        usageStore.RegisterProvider(provider);
        var monitor = new CopilotActivityMonitor();
        usageStore.RegisterActivityMonitor(monitor);
        disposableResources.Add(provider);
        disposableResources.Add(billingService);
        disposableResources.Add(billingClient);
        disposableResources.Add(gate);
        disposableResources.Add(monitor);
    }

    private static CopilotUsageProvider CreateCopilotProvider(
        CopilotRequestGate gate,
        CopilotBillingService billingService)
        => new(
            null,
            null,
            gate,
            billingService
        );

    private static void RegisterOpenCode(
        UsageStore usageStore,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var provider = new OpenCodeUsageProvider(rateLimitPolicy: rateLimitPolicy);
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new OpenCodeActivityMonitor());
        disposableResources.Add(provider);
    }

    private static void RegisterCline(
        UsageStore usageStore,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var provider = new ClineUsageProvider(rateLimitPolicy: rateLimitPolicy);
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new ClineActivityMonitor());
        disposableResources.Add(provider);
    }

    /// <summary>
    /// Applies the persisted monitoring preferences to every registered provider. Runs after registration so the
    /// identifiers are known, and before the HUD view model is built so a disabled provider never gets a ring.
    /// </summary>
    /// <param name="usageStore">The usage store owning the provider registry and the enablement gate.</param>
    private void ApplyProviderEnablement(UsageStore usageStore)
    {

        var settings = _providerSettingsStore.Load();

        Log.Information(
            "Resolving provider enablement from {SettingsFilePath}",
            _providerSettingsStore.FilePath
        );

        foreach (var providerId in usageStore.RegisteredProviderIds)
        {

            var isEnabled = settings.IsEnabled(providerId);

            usageStore.SetProviderEnabled(providerId, isEnabled);

            Log.Information(
                "Provider enablement resolved: {ProviderId} monitored {IsEnabled}",
                providerId,
                isEnabled
            );
        }
    }

    private SettingsViewModel CreateSettingsViewModel(UsageStore usageStore)
        => new(
            usageStore,
            _providerSettingsStore.SaveAsync,
            DispatchUiAction,
            new CadenceSettingsViewModel(
                usageStore,
                new RefreshSettingsStore(),
                new RateLimitSettingsStore(),
                _rateLimitPolicy ?? throw new InvalidOperationException("Rate-limit policy is not initialized.")
            )
        )
        {
            Updates = CreateUpdateSettingsViewModel(),
            HudSize = HudSizeSettingsViewModel.Create(_hudSizeStore, HudScale.Current),
            HudBackdrop = HudBackdropSettingsViewModel.Create(_hudBackdropStore, HudBackdropPreference.Current),
            HudPlacement = CreateHudPlacementSettingsViewModel(),
            Startup = Environment.ProcessPath is { } executablePath
                ? new StartupSettingsViewModel(StartupLaunchService.CreateDefault(), executablePath)
                : null
        };

    private void InitializeUi(UsageStore usageStore, List<IDisposable> disposableResources)
    {

        Log.Information("Initializing HUD window and presentation models...");

        _dialogService = new DialogService(() => _notchWindow);
        _notchViewModel = new NotchViewModel(usageStore, DispatchUiAction);
        HudScale.Current.Percent = _hudSizeStore.Load().ResolvedPercent;
        var hudBackdrop = _hudBackdropStore.Load();
        HudBackdropPreference.Current.IsEnabled = hudBackdrop.IsEnabled;
        HudBackdropPreference.Current.Transparency = hudBackdrop.TransparencyPercent;
        _lifetime = new ApplicationLifetime(usageStore, _dialogService, _notchViewModel, disposableResources);

        foreach (var resource in disposableResources.OfType<IAsyncDisposable>())
            _lifetime.TrackAsyncResource(resource);

        StartHudFeed(_notchViewModel);

        _actionsViewModel = new HudActionsViewModel(
            usageStore.RefreshNowAsync,
            ShutdownAsync,
            () => _dialogService.ShowSettings(_notchWindow, () => CreateSettingsViewModel(usageStore)),
            () => _dialogService.ShowAbout(_notchWindow),
            () => usageStore.CurrentSnapshots.Values,
            () => _dialogService.ShowProviderStatus(_notchWindow, () => new ProviderStatusViewModel(usageStore, DispatchUiAction))
        )
        {
            CheckForUpdatesAction = ShowUpdateDialog
        };

        ShowNotchWindow(_notchViewModel, _actionsViewModel);
        InitializeTray(disposableResources);
    }

    private void InitializeTray(List<IDisposable> disposableResources)
    {

        _visibility = new NotchVisibilityController(
            () => DispatchUiAction(() => _notchWindow!.ShowNotch()),
            () => DispatchUiAction(() => _notchWindow!.HideNotch()),
            initiallyVisible: true
        );

        var trayViewModel = new TrayIconViewModel(
            _actionsViewModel!,
            _visibility,
            new TrayMenuModel()
        )
        {
            CheckForUpdatesAction = ShowUpdateDialog
        };

        _trayHost = new TrayIconHost(
            new TaskbarIconAdapter(),
            trayViewModel,
            DispatchUiAction,
            new Uri("pack://application:,,,/Assets/logo.ico"),
            Log.Logger
        );

        disposableResources.Add(_trayHost);
        _trayHost.Initialize();

        _notchWindow!.ShouldInterceptClose = () => _visibility.ShouldInterceptClose;
        _notchWindow.CloseIntercepted = _visibility.Hide;
    }

    private Task ShutdownAsync()
    {

        _visibility!.AllowClose();

        return _lifetime!.ShutdownAsync();
    }

    private void DispatchUiAction(Action action)
    {

        if (Dispatcher.CheckAccess())
            action();
        else
            Dispatcher.Invoke(action);
    }

    private void ScheduleInitialRefresh()
    {

        if (_usageStore is null || _lifetime is null)
            return;

        Log.Information("Dispatching initial usage refresh in background...");

        var startupTask = _usageStore.RefreshNowAsync(_lifetime.LifetimeToken);
        _lifetime.TrackStartupTask(startupTask);
    }
}
