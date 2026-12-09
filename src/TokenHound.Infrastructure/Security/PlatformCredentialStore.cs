using TokenHound.Core.Contracts;

namespace TokenHound.Infrastructure.Security;

/// <summary>
/// Selects the platform-appropriate read-only <see cref="ICredentialStore"/> implementation.
/// </summary>
public static class PlatformCredentialStore
{
    /// <summary>
    /// Creates the default credential store for the current operating system.
    /// </summary>
    /// <returns>The platform credential store.</returns>
    public static ICredentialStore CreateDefault()
        => OperatingSystem.IsLinux()
            ? new LinuxSecretStore()
            : new WindowsCredentialManager();
}
