namespace TokenHound.Infrastructure.Startup;

/// <summary>
/// Selects the platform-appropriate <see cref="IStartupLaunchService"/> implementation.
/// </summary>
public static class PlatformStartupLaunchService
{
    /// <summary>
    /// Creates the default startup launch service for the current operating system.
    /// </summary>
    /// <returns>The platform startup launch service.</returns>
    public static IStartupLaunchService CreateDefault()
        => OperatingSystem.IsWindows()
            ? StartupLaunchService.CreateDefault()
            : XdgStartupLaunchService.CreateDefault();
}
