using AwesomeAssertions;
using System.Collections.Generic;
using System.Threading.Tasks;
using TokenHound.Infrastructure.Security;
using Xunit;

namespace TokenHound.Infrastructure.Tests.Security;

/// <summary>
/// Verifies <see cref="LinuxSecretStore"/> query construction and read-only lookup handling.
/// </summary>
public sealed class LinuxSecretStoreTests
{
    /// <summary>
    /// Verifies targets like <c>gemini:antigravity</c> probe service+username before falling back to service.
    /// </summary>
    [Fact]
    public void BuildLookupQueries_SplitsServiceAndUsernameTargets()
    {

        var queries = LinuxSecretStore.BuildLookupQueries("gemini:antigravity");

        queries.Should().HaveCount(2);
        queries[0].Should().Equal(["lookup", "service", "gemini", "username", "antigravity"]);
        queries[1].Should().Equal(["lookup", "service", "gemini:antigravity"]);
    }

    /// <summary>
    /// Verifies URL-qualified targets like Copilot CLI do not split on <c>https://</c>.
    /// </summary>
    [Fact]
    public void BuildLookupQueries_DoesNotSplitSchemeTargets()
    {

        var queries = LinuxSecretStore.BuildLookupQueries("https://github.com:octocat.copilot-cli");

        queries.Should().ContainSingle();
        queries[0].Should().Equal(["lookup", "service", "https://github.com:octocat.copilot-cli"]);
    }

    /// <summary>
    /// Verifies trimmed secret return on hit and null return when lookups yield nothing.
    /// </summary>
    [Fact]
    public async Task ReadCredentialAsync_ReturnsTrimmedSecretOrNull()
    {

        var hitStore = new LinuxSecretStore(
            static (args, _) => ValueTask.FromResult<string?>(
                args.Count == 3 && args[2] == "copilot-cli" ? "  gho_secret_123 \n" : null
            )
        );
        var missStore = new LinuxSecretStore(static (_, _) => ValueTask.FromResult<string?>(null));

        var secret = await hitStore.ReadCredentialAsync("copilot-cli", TestContext.Current.CancellationToken);
        var missing = await missStore.ReadCredentialAsync("copilot-cli", TestContext.Current.CancellationToken);

        secret.Should().Be("gho_secret_123");
        missing.Should().BeNull();
    }
}
