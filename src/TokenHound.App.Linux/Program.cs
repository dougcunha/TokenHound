namespace TokenHound.App.Linux;

/// <summary>
/// Application entry point for TokenHound on Linux (GTK4 + <c>gtk4-layer-shell</c>).
/// </summary>
public static class Program
{
    private const string APPLICATION_ID = "com.tokenhound.app";

    /// <summary>
    /// Starts the TokenHound GTK4 desktop application.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>The application exit code.</returns>
    [STAThread]
    public static int Main(string[] args)
    {

        var application = Gtk.Application.New(APPLICATION_ID, Gio.ApplicationFlags.FlagsNone);
        LinuxAppHost? host = null;

        application.OnActivate += (sender, _) =>
        {
            host ??= new LinuxAppHost((Gtk.Application)sender);
            host.Start();
        };

        return application.RunWithSynchronizationContext(args);
    }
}
