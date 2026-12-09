using Serilog;
using TokenHound.App.Linux.UI;
using TokenHound.App.Presentation;
using TokenHound.Infrastructure.Configuration;
using TokenHound.Infrastructure.Logging;

namespace TokenHound.App.Linux;

/// <summary>
/// Configures Serilog logging, GTK4 dark CSS styling, HUD scale, and application icon paths on Linux.
/// </summary>
internal static class LinuxLoggingSetup
{
    public static void Initialize(HudSizeStore hudSizeStore)
    {

        var settings = LogConfigurationLoader.Load();
        var appInfo = ApplicationInfo.Current;
        var stateRoot = Environment.GetEnvironmentVariable("XDG_STATE_HOME");

        if (string.IsNullOrWhiteSpace(stateRoot))
            stateRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "state");

        var baseDir = Path.Combine(stateRoot, "TokenHound");

        LoggingBootstrapper.Initialize(settings, appInfo.Name, baseDir);
        LoggingBootstrapper.LogHeader(Log.Logger, appInfo.Name, appInfo.DisplayVersion);

        HudStyles.Apply();
        HudScale.Current.Percent = hudSizeStore.Load().ResolvedPercent;

        var display = Gdk.Display.GetDefault();

        if (display is null)
            return;

        var iconTheme = Gtk.IconTheme.GetForDisplay(display);
        var assetsPath = Path.Combine(AppContext.BaseDirectory, "Assets");

        if (Directory.Exists(assetsPath))
            iconTheme.AddSearchPath(assetsPath);

        Gtk.Window.SetDefaultIconName("tokenhound");
    }
}
