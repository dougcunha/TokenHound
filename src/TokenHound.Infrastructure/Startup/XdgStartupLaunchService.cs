using Serilog;
using System;
using System.IO;
using System.Text;

namespace TokenHound.Infrastructure.Startup;

/// <summary>
/// Manages the Freedesktop XDG autostart <c>.desktop</c> entry on Linux.
/// </summary>
public sealed class XdgStartupLaunchService : IStartupLaunchService
{
    /// <summary>
    /// The desktop entry file name created under the XDG autostart directory.
    /// </summary>
    public const string DESKTOP_FILE_NAME = "tokenhound.desktop";

    private static readonly ILogger LOGGER = Log.ForContext<XdgStartupLaunchService>();

    private readonly string _autostartDirectory;

    /// <summary>
    /// Initializes a new instance of the <see cref="XdgStartupLaunchService"/> class.
    /// </summary>
    /// <param name="autostartDirectory">The XDG autostart directory holding <c>tokenhound.desktop</c>.</param>
    public XdgStartupLaunchService(string autostartDirectory)
    {

        ArgumentException.ThrowIfNullOrWhiteSpace(autostartDirectory);

        _autostartDirectory = autostartDirectory;
    }

    /// <summary>
    /// Gets the full path of the autostart desktop entry file.
    /// </summary>
    public string DesktopFilePath
        => Path.Combine(_autostartDirectory, DESKTOP_FILE_NAME);

    /// <summary>
    /// Creates a service bound to the current user's XDG autostart directory.
    /// </summary>
    /// <returns>The configured <see cref="XdgStartupLaunchService"/>.</returns>
    public static XdgStartupLaunchService CreateDefault()
        => new(ResolveAutostartDirectory());

    /// <summary>
    /// Resolves <c>$XDG_CONFIG_HOME/autostart</c> or <c>~/.config/autostart</c>.
    /// </summary>
    /// <returns>The resolved autostart directory path.</returns>
    public static string ResolveAutostartDirectory()
    {

        var xdgConfigHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");

        if (!string.IsNullOrWhiteSpace(xdgConfigHome))
            return Path.Combine(xdgConfigHome, "autostart");

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        if (!string.IsNullOrWhiteSpace(appData))
            return Path.Combine(appData, "autostart");

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return Path.Combine(home, ".config", "autostart");
    }

    /// <inheritdoc />
    public bool IsEnabled()
    {

        if (!File.Exists(DesktopFilePath))
            return false;

        foreach (var rawLine in File.ReadLines(DesktopFilePath))
        {

            var line = rawLine.Trim();

            if (string.Equals(line, "Hidden=true", StringComparison.OrdinalIgnoreCase))
                return false;

            if (string.Equals(line, "X-GNOME-Autostart-enabled=false", StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    /// <inheritdoc />
    public void Enable(string executablePath)
    {

        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        Directory.CreateDirectory(_autostartDirectory);

        var content = BuildDesktopEntry(executablePath);
        File.WriteAllText(DesktopFilePath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        LOGGER.Information("XDG autostart entry {Operation} for {ExecutablePath}", nameof(Enable), executablePath);
    }

    /// <inheritdoc />
    public void Disable()
    {

        if (!File.Exists(DesktopFilePath))
            return;

        File.Delete(DesktopFilePath);
        LOGGER.Information("XDG autostart entry {Operation} at {DesktopFilePath}", nameof(Disable), DesktopFilePath);
    }

    private static string BuildDesktopEntry(string executablePath)
    {

        var escapedExec = executablePath.Replace("\"", "\\\"", StringComparison.Ordinal);

        return string.Join(
            '\n',
            "[Desktop Entry]",
            "Type=Application",
            "Name=TokenHound",
            "Comment=Monitor LLM token usage and agent activity",
            $"Exec=\"{escapedExec}\"",
            "Terminal=false",
            "X-GNOME-Autostart-enabled=true",
            string.Empty
        );
    }
}
