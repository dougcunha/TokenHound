using Serilog;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using TokenHound.App.Linux.UI;
using TokenHound.App.UI.Tray;
using TokenHound.App.ViewModels;
using TokenHound.Core.Models;
using TokenHound.Infrastructure.Configuration;
using TokenHound.Infrastructure.Updates;

namespace TokenHound.App.Linux;

/// <summary>
/// Composes Linux self-update services, periodic checking, archive application, and the GTK4 update dialog.
/// </summary>
internal sealed class LinuxUpdateCoordinator : IDisposable
{
    private const string NOTIFICATION_TITLE = "TokenHound update available";
    private const string LAUNCHER_NAME = "tokenhound";
    private const string DEFAULT_BINARY_NAME = "TokenHound.App.Linux";

    private readonly Action<Action> _dispatch;
    private readonly Func<Task> _requestShutdown;
    private readonly UpdateSettingsStore _settingsStore = new();
    private readonly UpdateRequestGate _gate;
    private readonly GitHubReleaseClient _client;
    private readonly UpdateCheckService _checkService;
    private readonly UpdateDialog _dialog;

    private UpdateCheckOutcome? _pendingOutcome;
    private bool _disposed;

    public LinuxUpdateCoordinator(
        Gtk.Application application,
        Action<Action> dispatch,
        Func<Task> requestShutdown)
    {

        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(dispatch);
        ArgumentNullException.ThrowIfNull(requestShutdown);

        _dispatch = dispatch;
        _requestShutdown = requestShutdown;

        var currentVersion = RunningVersion.Resolve(typeof(Program).Assembly);
        _gate = new UpdateRequestGate(new UpdateStateStore());
        _client = new GitHubReleaseClient(currentVersion?.ToString() ?? UpdateMessages.UNKNOWN_VERSION);
        _checkService = new UpdateCheckService(_client, _gate, _settingsStore, currentVersion);
        _dialog = new UpdateDialog(application, dispatch);
    }

    public UpdateSettingsViewModel CreateSettingsViewModel()
        => new(_settingsStore);

    public void StartScheduler(
        CancellationToken lifetimeToken,
        List<Task> startupTasks,
        TrayIconHost? trayHost)
    {

        var scheduler = new UpdateCheckScheduler(
            _settingsStore.Load,
            () => _gate.LastCheckUtc,
            ct => _checkService.CheckAsync(UpdateCheckTrigger.Scheduled, ct)
        );

        scheduler.UpdateAvailable += (_, outcome) => OnUpdateAvailable(outcome, trayHost);

        if (trayHost is not null)
            trayHost.NotificationClicked += (_, _) => OnNotificationClicked();

        startupTasks.Add(Task.Run(() => scheduler.RunAsync(lifetimeToken), lifetimeToken));
    }

    public void ShowDialog()
        => _dialog.Show(CreateDialogViewModel).StartCheck();

    public void CloseDialog()
        => _dialog.Close();

    public void Dispose()
    {

        if (_disposed)
            return;

        _disposed = true;
        _checkService.Dispose();
        _gate.Dispose();
        _client.Dispose();
    }

    private void OnUpdateAvailable(UpdateCheckOutcome outcome, TrayIconHost? trayHost)
    {

        _pendingOutcome = outcome;

        var version = outcome.LatestVersion?.ToString() ?? outcome.Release?.TagName ?? string.Empty;

        _dispatch(() => trayHost?.ShowNotification(NOTIFICATION_TITLE, $"TokenHound {version} is available. Click to review."));
    }

    private void OnNotificationClicked()
    {

        if (_pendingOutcome is { } outcome)
        {

            _dialog.Show(CreateDialogViewModel).ShowOutcome(outcome);

            return;
        }

        ShowDialog();
    }

    private UpdateViewModel CreateDialogViewModel()
        => new(new UpdateDialogDependencies
        {
            CheckAsync = ct => _checkService.CheckAsync(UpdateCheckTrigger.Manual, ct),
            SaveSkippedVersionAsync = SaveSkippedVersionAsync,
            CurrentVersion = _checkService.CurrentVersion,
            ApplyAsync = ApplyUpdateAsync,
            RequestShutdown = RequestShutdown,
            OpenUrl = OpenUrl
        });

    private async Task<bool> SaveSkippedVersionAsync(string version, CancellationToken cancellationToken)
    {

        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);

        return await _settingsStore.SaveAsync(settings with { SkippedVersion = version }, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<UpdateApplyResult> ApplyUpdateAsync(
        ReleaseInfo release,
        IProgress<double> progress,
        CancellationToken cancellationToken)
    {

        var appDirectory = AppContext.BaseDirectory;
        var executableName = ResolveSwapExecutableName(appDirectory);

        using var downloader = new UpdateDownloader();
        var applier = new PortableUpdateApplier(new UpdateSwapJournal());
        var coordinator = new UpdateApplyCoordinator(new UpdateApplySteps
        {
            Mode = InstallMode.Portable,
            Platform = OSPlatform.Linux,
            Architecture = RuntimeInformation.ProcessArchitecture,
            IsWritable = () => InstallModeDetector.IsWritable(appDirectory),
            DownloadAsync = downloader.DownloadAsync,
            ApplyPortable = archivePath => applier.Apply(archivePath, appDirectory, executableName),
            LaunchInstaller = static _ => { }
        });

        return await coordinator.ApplyAsync(release, progress, cancellationToken).ConfigureAwait(false);
    }

    private static string ResolveSwapExecutableName(string appDirectory)
    {

        if (File.Exists(Path.Combine(appDirectory, LAUNCHER_NAME)))
            return LAUNCHER_NAME;

        return Path.GetFileName(Environment.ProcessPath) ?? DEFAULT_BINARY_NAME;
    }

    private void RequestShutdown()
    {

        Log.Information("Shutting down for Linux portable update");
        _ = _requestShutdown();
    }

    private static void OpenUrl(Uri url)
    {

        if (!string.Equals(url.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            Log.Warning("Refused to open non-HTTPS update link {Url}", url);

            return;
        }

        try
        {

            var startInfo = new ProcessStartInfo("xdg-open") { UseShellExecute = false };
            startInfo.ArgumentList.Add(url.AbsoluteUri);
            Process.Start(startInfo)?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {

            Log.Warning(ex, "Could not open update link {Url}", url);
        }
    }
}
