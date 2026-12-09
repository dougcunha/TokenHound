using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using TokenHound.Core.Contracts;

namespace TokenHound.Infrastructure.Security;

/// <summary>
/// Provides read-only credential retrieval from the Freedesktop Secret Service via <c>secret-tool</c>.
/// </summary>
public sealed class LinuxSecretStore : ICredentialStore
{
    private const string SECRET_TOOL_EXECUTABLE = "secret-tool";
    private static readonly TimeSpan LOOKUP_TIMEOUT = TimeSpan.FromSeconds(2);

    private readonly Func<IReadOnlyList<string>, CancellationToken, ValueTask<string?>> _lookupRunner;

    /// <summary>
    /// Initializes a new instance of the <see cref="LinuxSecretStore"/> class.
    /// </summary>
    /// <param name="lookupRunner">Optional runner override for testing.</param>
    public LinuxSecretStore(
        Func<IReadOnlyList<string>, CancellationToken, ValueTask<string?>>? lookupRunner = null)
        => _lookupRunner = lookupRunner ?? RunSecretToolAsync;

    /// <inheritdoc />
    public async ValueTask<string?> ReadCredentialAsync(
        string target,
        CancellationToken cancellationToken = default)
    {

        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var arguments in BuildLookupQueries(target))
        {

            var value = await _lookupRunner(arguments, cancellationToken).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        return null;
    }

    internal static IReadOnlyList<IReadOnlyList<string>> BuildLookupQueries(string target)
    {

        if (!target.Contains("://", StringComparison.Ordinal))
        {

            var separatorIndex = target.IndexOf(':');

            if (separatorIndex > 0 && separatorIndex < target.Length - 1)
            {

                var service = target[..separatorIndex];
                var username = target[(separatorIndex + 1)..];

                return
                [
                    ["lookup", "service", service, "username", username],
                    ["lookup", "service", target]
                ];
            }
        }

        return [["lookup", "service", target]];
    }

    private static async ValueTask<string?> RunSecretToolAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {

        if (!OperatingSystem.IsLinux())
            return null;

        var startInfo = new ProcessStartInfo(SECRET_TOOL_EXECUTABLE)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        try
        {

            using var process = Process.Start(startInfo);

            if (process is null)
                return null;

            using var timeoutCts = new CancellationTokenSource(LOOKUP_TIMEOUT);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutCts.Token
            );

            var output = await process.StandardOutput.ReadToEndAsync(linkedCts.Token).ConfigureAwait(false);
            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);

            return process.ExitCode == 0 && !string.IsNullOrWhiteSpace(output)
                ? output
                : null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {

            throw;
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or InvalidOperationException or Win32Exception)
        {

            return null;
        }
    }
}
