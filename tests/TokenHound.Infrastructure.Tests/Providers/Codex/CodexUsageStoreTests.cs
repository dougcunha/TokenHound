using AwesomeAssertions;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TokenHound.Core.Models;
using TokenHound.Infrastructure.Engine;
using TokenHound.Infrastructure.Providers.Codex;

namespace TokenHound.Infrastructure.Tests.Providers;

/// <summary>Verifies Codex polling recovery through UsageStore when quota resets or legacy backoff exists.</summary>
public sealed class CodexUsageStoreTests
{
    /// <summary>
    /// Verifies that a legacy persisted backoff deadline and a quota-exhausted reading do not stop Codex
    /// from polling and immediately picking up a subsequent quota reset.
    /// </summary>
    [Fact]
    public async Task RefreshNowAsync_WhenLegacyBackoffExistsAndQuotaResets_ContinuesPollingAndRecovers()
    {

        var directory = CreateTempDirectory();

        try
        {
            var futureReset = DateTimeOffset.UtcNow.AddHours(4);
            await SeedLegacyBackoffAsync(directory, futureReset);

            var archive = new UsageArchive(directory);
            using var store = new UsageStore(archive: archive);
            using var codex = CreateSequentialProvider(
                BuildResponse(100.0, "rate_limit_reached", futureReset.ToUnixTimeSeconds()),
                BuildResponse(16.0, null, futureReset.AddHours(1).ToUnixTimeSeconds())
            );
            store.RegisterProvider(codex);

            await store.RefreshNowAsync(TestContext.Current.CancellationToken);

            var limited = store.CurrentSnapshots[CodexUsageProvider.PROVIDER_ID];
            limited.Status.Should().Be(ProviderStatus.Ok);
            limited.LimitWindows[0].UsedFraction.Should().Be(1.0);
            limited.ActiveBlock.Should().NotBeNull();
            limited.ActiveBlock!.IsBlocked.Should().BeTrue();

            await store.RefreshNowAsync(TestContext.Current.CancellationToken);

            var recovered = store.CurrentSnapshots[CodexUsageProvider.PROVIDER_ID];
            recovered.Status.Should().Be(ProviderStatus.Ok);
            recovered.LimitWindows[0].UsedFraction.Should().Be(0.16);
            recovered.ActiveBlock.Should().BeNull();
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    /// <summary>
    /// Verifies that Codex hitting its usage limit does not persist a polling backoff deadline in state.json.
    /// </summary>
    [Fact]
    public async Task RefreshNowAsync_WhenCodexReachesUsageLimit_DoesNotPersistBackoffDeadline()
    {

        var directory = CreateTempDirectory();

        try
        {
            var futureReset = DateTimeOffset.UtcNow.AddHours(4);
            var archive = new UsageArchive(directory);
            using var store = new UsageStore(archive: archive);
            using var codex = CreateSequentialProvider(
                BuildResponse(100.0, "rate_limit_reached", futureReset.ToUnixTimeSeconds())
            );
            store.RegisterProvider(codex);

            await store.RefreshNowAsync(TestContext.Current.CancellationToken);

            archive.Load().BackoffDeadlines.Should().NotContainKey(CodexUsageProvider.PROVIDER_ID);
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    private static async Task SeedLegacyBackoffAsync(string directory, DateTimeOffset deadlineUtc)
    {

        using var archive = new UsageArchive(directory);
        await archive.SaveBackoffDeadlineAsync(
            CodexUsageProvider.PROVIDER_ID,
            deadlineUtc,
            TestContext.Current.CancellationToken
        );
    }

    private static CodexUsageProvider CreateSequentialProvider(params string[] responses)
    {

        var process = new SequentialProcess(responses);
        var client = new CodexAppServerClient(
            new SequentialProcessFactory(process),
            static () => "codex.exe"
        );

        return new CodexUsageProvider(appServerClient: client);
    }

    private static string BuildResponse(
        double usedPercent,
        string? rateLimitReachedType,
        long resetsAtUnixSeconds)
    {

        var reasonJson = rateLimitReachedType is null ? "null" : $"\"{rateLimitReachedType}\"";

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{{\"rateLimits\":{{\"planType\":\"plus\",\"rateLimitReachedType\":{reasonJson},\"primary\":{{\"usedPercent\":{usedPercent},\"windowDurationMins\":300,\"resetsAt\":{resetsAtUnixSeconds}}}}}}}"
        );
    }

    private static string CreateTempDirectory()
    {

        var path = Path.Combine(
            Path.GetTempPath(),
            "TokenHound",
            $"codex-store-tests-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(path);

        return path;
    }

    private static void DeleteTempDirectory(string path)
    {

        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }

    private sealed class SequentialProcessFactory(CodexAppServerClient.ICodexProcess process)
        : CodexAppServerClient.ICodexProcessFactory
    {
        public CodexAppServerClient.ICodexProcess Start(string executablePath, string arguments)
            => process;
    }

    private sealed class SequentialProcess : CodexAppServerClient.ICodexProcess
    {
        private readonly Queue<string> _lines;

        public SequentialProcess(IReadOnlyList<string> rateLimitResults)
        {

            _lines = new Queue<string>();
            _lines.Enqueue("{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{}}");

            for (var index = 0; index < rateLimitResults.Count; index++)
                _lines.Enqueue($"{{\"jsonrpc\":\"2.0\",\"id\":{index + 2},\"result\":{rateLimitResults[index]}}}");

            StandardOutput = new QueueTextReader(_lines);
        }

        public TextWriter StandardInput { get; } = new StringWriter();

        public TextReader StandardOutput { get; }

        public bool HasExited { get; private set; }

        public void Kill()
            => HasExited = true;

        public void Dispose()
        {
        }
    }

    private sealed class QueueTextReader(Queue<string> lines) : TextReader
    {
        public override ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult(ReadNextLine(lines));

        private static string? ReadNextLine(Queue<string> queue)
            => queue.Count > 0 ? queue.Dequeue() : null;
    }
}
