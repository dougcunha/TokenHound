using TokenHound.Infrastructure.System;
using TokenHound.Infrastructure.Updates;

namespace TokenHound.App.Linux;

/// <summary>
/// Application entry point for TokenHound on Linux (GTK4 + <c>gtk4-layer-shell</c>).
/// </summary>
public static class Program
{
    private const string APPLICATION_ID = "com.tokenhound.app";
    private static readonly TimeSpan PREVIOUS_INSTANCE_WAIT = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Starts the TokenHound GTK4 desktop application.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>The application exit code.</returns>
    [STAThread]
    public static int Main(string[] args)
    {

        using var instanceMutex = AcquireInstanceMutex(args);
        var gtkArgs = FilterUpdateArgument(args);

        var application = Gtk.Application.New(APPLICATION_ID, Gio.ApplicationFlags.FlagsNone);
        LinuxAppHost? host = null;

        application.OnActivate += (sender, _) =>
        {
            host ??= new LinuxAppHost((Gtk.Application)sender);
            host.Start();
        };

        return application.RunWithSynchronizationContext(gtkArgs);
    }

    private static ApplicationInstanceMutex AcquireInstanceMutex(string[] args)
    {

        var updated = args.Contains(PortableUpdateApplier.UPDATED_ARGUMENT, StringComparer.OrdinalIgnoreCase);
        var mutex = new ApplicationInstanceMutex();

        if (mutex.TryAcquire(updated ? PREVIOUS_INSTANCE_WAIT : TimeSpan.Zero))
            new UpdateSwapJournal().CleanupAfterUpdate();

        return mutex;
    }

    private static string[] FilterUpdateArgument(string[] args)
        => [.. args.Where(static arg => !string.Equals(arg, PortableUpdateApplier.UPDATED_ARGUMENT, StringComparison.OrdinalIgnoreCase))];
}
