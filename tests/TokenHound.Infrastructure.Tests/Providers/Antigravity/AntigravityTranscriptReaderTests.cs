using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TokenHound.Infrastructure.Providers.Antigravity;
using Xunit;

namespace TokenHound.Infrastructure.Tests.Providers.Antigravity;

/// <summary>
/// Unit tests for <see cref="AntigravityTranscriptReader"/>.
/// </summary>
public sealed class AntigravityTranscriptReaderTests
{
    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = utcNow;

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow()
            => Now;
    }

    private static readonly DateTimeOffset TODAY = new(DateTime.Today.AddHours(12));

    private static string ModelTurn(DateTimeOffset time)
        => $$"""{"source":"MODEL","created_at":"{{time:O}}"}""";

    /// <summary>Handles long JSON, malformed records and a final line without a newline.</summary>
    [Fact]
    public async Task CountsAcrossBufferBoundariesAndMixedLineEndings()
    {

        var root = Directory.CreateTempSubdirectory();

        try
        {

            var path = Path.Combine(root.FullName, "transcript.jsonl");
            var turn = ModelTurn(TODAY);
            var longTurn = turn[..^1] + ",\"text\":\"" + new string('x', 100_000) + "\"}";
            File.WriteAllText(path, $"{turn}\r\n{longTurn}\r{{bad json\n{turn}");
            using var reader = new AntigravityTranscriptReader([root.FullName], new FakeTimeProvider(TODAY));
            Assert.Equal(3, await reader.CountTodayModelRequestsAsync(TestContext.Current.CancellationToken));
        }
        finally
        {

            root.Delete(true);
        }
    }

    /// <summary>Periodically reconciles paths even without file system events.</summary>
    [Fact]
    public void IndexRecoversMissedChangesWithoutScanningEveryPoll()
    {

        var clock = new FakeTimeProvider(TODAY);
        using var index = new AntigravityTranscriptIndex(clock);
        var scans = 0;

        string[] Scan()
            => ++scans == 1 ? [] : ["transcript.jsonl"];

        Assert.Empty(index.GetPaths([], Scan));
        Assert.Empty(index.GetPaths([], Scan));
        clock.Now = TODAY.AddMinutes(5);
        Assert.Single(index.GetPaths([], Scan));
        Assert.Equal(2, scans);
    }

    /// <summary>Rechecks file metadata and local day before reusing daily counts.</summary>
    [Fact]
    public async Task DailyCountsTrackAppendRewriteDeletionAndMidnight()
    {

        var root = Directory.CreateTempSubdirectory();

        try
        {

            var path = Path.Combine(root.FullName, "transcript.jsonl");
            var clock = new FakeTimeProvider(TODAY);
            using var reader = new AntigravityTranscriptReader([root.FullName], clock, watchChanges: true);
            var token = TestContext.Current.CancellationToken;
            File.WriteAllLines(path, [ModelTurn(TODAY)]);
            var written = File.GetLastWriteTimeUtc(path);
            Assert.Equal(1, await reader.CountTodayModelRequestsAsync(token));
            File.AppendAllLines(path, [ModelTurn(TODAY)]);
            File.SetLastWriteTimeUtc(path, written);
            Assert.Equal(2, await reader.CountTodayModelRequestsAsync(token));
            File.WriteAllLines(path, [ModelTurn(TODAY), ModelTurn(TODAY.AddDays(1))]);
            File.SetLastWriteTimeUtc(path, written.AddSeconds(5));
            Assert.Equal(1, await reader.CountTodayModelRequestsAsync(token));
            clock.Now = TODAY.AddDays(2);
            Assert.Equal(0, await reader.CountTodayModelRequestsAsync(token));
            File.Delete(path);
            Assert.Null(reader.GetLatestTranscriptWriteTimeUtc());
        }
        finally
        {

            root.Delete(true);
        }
    }

    /// <summary>Retries a temporarily locked transcript even when its timestamp is unchanged.</summary>
    [Fact]
    public async Task ReadFailureDoesNotCacheZero()
    {

        var root = Directory.CreateTempSubdirectory();

        try
        {

            var path = Path.Combine(root.FullName, "transcript.jsonl");
            File.WriteAllLines(path, [ModelTurn(TODAY)]);
            using var reader = new AntigravityTranscriptReader([root.FullName], new FakeTimeProvider(TODAY));
            var token = TestContext.Current.CancellationToken;

            using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.Equal(0, await reader.CountTodayModelRequestsAsync(token));

            Assert.Equal(1, await reader.CountTodayModelRequestsAsync(token));
        }
        finally
        {

            root.Delete(true);
        }
    }

    /// <summary>Discovers nested transcripts after the initial empty scan.</summary>
    [Fact]
    public async Task WatcherDetectsNewTranscriptsAndPollTracksWrites()
    {

        var root = Directory.CreateTempSubdirectory();

        try
        {

            using var reader = new AntigravityTranscriptReader([root.FullName], watchChanges: true);
            Assert.Null(reader.GetLatestTranscriptWriteTimeUtc());
            var folder = root.CreateSubdirectory("conversation");
            var path = Path.Combine(folder.FullName, "transcript.jsonl");
            File.WriteAllText(path, ModelTurn(TODAY));

            for (var i = 0; i < 100 && reader.GetLatestTranscriptWriteTimeUtc() is null; i++)
                await Task.Delay(50, TestContext.Current.CancellationToken);

            Assert.NotNull(reader.GetLatestTranscriptWriteTimeUtc());
            File.SetLastWriteTimeUtc(path, TODAY.UtcDateTime);
            Assert.Equal(TODAY, reader.GetLatestTranscriptWriteTimeUtc());
        }
        finally
        {

            root.Delete(true);
        }
    }

    [Fact]
    public async Task CountTodayModelRequestsAsync_CountsOnlyModelTurnsFromToday()
    {
        // Arrange
        var tempDir = Path.Combine(Path.GetTempPath(), $"antigravity_test_{Guid.NewGuid():N}");
        var brainDir = Path.Combine(tempDir, "conv1", ".system_generated", "logs");
        Directory.CreateDirectory(brainDir);

        var fixedNow = new DateTimeOffset(2026, 9, 6, 15, 0, 0, TimeSpan.Zero);
        var timeProvider = new FakeTimeProvider(fixedNow);

        var transcriptPath = Path.Combine(brainDir, "transcript.jsonl");

        var lines = new[]
        {
            """{"step_index": 1, "source": "MODEL", "type": "PLANNER_RESPONSE", "created_at": "2026-09-06T14:00:00.000Z"}""",
            """{"step_index": 2, "source": "USER", "type": "USER_INPUT", "created_at": "2026-09-06T14:05:00.000Z"}""",
            """{"step_index": 3, "source": "MODEL", "type": "PLANNER_RESPONSE", "created_at": "2026-09-06T14:10:00.000Z"}""",
            """{"step_index": 4, "source": "SYSTEM", "type": "SYSTEM_CHECKPOINT", "created_at": "2026-09-06T14:15:00.000Z"}""",
            """{"step_index": 5, "source": "MODEL", "type": "PLANNER_RESPONSE", "created_at": "2026-09-05T20:00:00.000Z"}""", // Yesterday
            """{invalid json}""",
            ""
        };

        await File.WriteAllLinesAsync(transcriptPath, lines, TestContext.Current.CancellationToken);

        try
        {
            var reader = new AntigravityTranscriptReader([tempDir], timeProvider);

            // Act
            var count = await reader.CountTodayModelRequestsAsync(TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(2, count);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task CountTodayModelRequestsAsync_WhenNoFiles_ReturnsZero()
    {
        // Arrange
        var tempDir = Path.Combine(Path.GetTempPath(), $"antigravity_empty_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var reader = new AntigravityTranscriptReader([tempDir]);

            // Act
            var count = await reader.CountTodayModelRequestsAsync(TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(0, count);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task CountTodayModelRequestsAsync_PropagatesCancellation()
    {
        // Arrange
        var reader = new AntigravityTranscriptReader(["C:\\nonexistent_dummy_path_123"]);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await reader.CountTodayModelRequestsAsync(cts.Token);
        });
    }
}
