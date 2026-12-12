using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TokenHound.Infrastructure.Providers.Antigravity;

/// <summary>
/// Aggregates Antigravity activity by parsing local transcript files.
/// </summary>
public sealed class AntigravityTranscriptReader : IDisposable
{
    private readonly IReadOnlyList<string> _searchDirectories;
    private readonly TimeProvider _timeProvider;

    private readonly AntigravityTranscriptIndex? _index;
    private volatile Dictionary<string, DailyCount> _counts = [];

    private readonly record struct DailyCount(DateOnly Day, DateTime Written, long Length, int Requests);

    /// <summary>
    /// Initializes a new instance of the <see cref="AntigravityTranscriptReader"/> class.
    /// </summary>
    /// <param name="searchDirectories">Optional list of directories to scan for brain transcripts.</param>
    /// <param name="timeProvider">Optional time provider for testing.</param>
    /// <param name="watchChanges">Reuse discovered paths with recursive file notifications.</param>
    public AntigravityTranscriptReader(
        IEnumerable<string>? searchDirectories = null,
        TimeProvider? timeProvider = null,
        bool watchChanges = false)
    {

        _timeProvider = timeProvider ?? TimeProvider.System;
        _index = watchChanges ? new AntigravityTranscriptIndex(_timeProvider) : null;

        if (searchDirectories is not null)
        {
            _searchDirectories = [.. searchDirectories];
        }
        else
        {
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            _searchDirectories =
            [
                Path.Combine(userProfile, ".gemini", "antigravity", "brain"),
                Path.Combine(userProfile, ".gemini", "antigravity-cli", "brain")
            ];
        }
    }

    /// <summary>
    /// Counts the total number of model turns executed during the current local calendar day.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The count of model turns, or 0 if none found.</returns>
    public async ValueTask<int> CountTodayModelRequestsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var localNow = _timeProvider.GetLocalNow();
        var today = DateOnly.FromDateTime(localNow.DateTime);
        var counts = new Dictionary<string, DailyCount>();
        int totalRequests = 0;

        foreach (var file in GetTranscriptPaths())
        {

            cancellationToken.ThrowIfCancellationRequested();
            var count = await ReadDailyCountAsync(file, today, cancellationToken).ConfigureAwait(false);

            if (count is not { } result)
                continue;

            counts[file] = result;
            totalRequests += result.Requests;
        }

        // Publish only completed scans and drop entries for removed files.
        _counts = counts;

        return totalRequests;
    }

    private async ValueTask<DailyCount?> ReadDailyCountAsync(string path, DateOnly day, CancellationToken token)
    {

        try
        {

            var file = new FileInfo(path);
            var written = file.LastWriteTimeUtc;
            var length = file.Length;

            if (_counts.TryGetValue(path, out var cached) && cached.Day == day &&
                cached.Written == written && cached.Length == length)
                return cached;

            var requests = await AntigravityTranscriptCounter.CountAsync(path, day, token).ConfigureAwait(false);

            return new DailyCount(
                day,
                written,
                length,
                requests
            );
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {

            return null;
        }
    }

    /// <summary>
    /// Gets the most recent write timestamp across all discovered transcript files.
    /// </summary>
    /// <returns>Latest UTC timestamp, or null if no transcripts exist.</returns>
    public DateTimeOffset? GetLatestTranscriptWriteTimeUtc()
    {
        DateTimeOffset? latest = null;

        foreach (var path in GetTranscriptPaths())
        {

            var file = new FileInfo(path);

            if (file.Exists && (latest is null || file.LastWriteTimeUtc > latest.Value.UtcDateTime))
                latest = new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero);
        }

        return latest;
    }

    /// <summary>
    /// Determines whether any transcript files or brain directories exist on the system.
    /// </summary>
    /// <returns>True if at least one transcript file or brain directory exists; otherwise, false.</returns>
    public bool HasAnyTranscripts()
    {

        foreach (var root in _searchDirectories)
        {

            if (Directory.Exists(root))
                return true;
        }

        return false;
    }

    /// <inheritdoc />
    public void Dispose()
        => _index?.Dispose();

    private IEnumerable<string> GetTranscriptPaths()
        => _index?.GetPaths(_searchDirectories, EnumerateTranscriptFiles) ?? EnumerateTranscriptFiles();

    private IEnumerable<string> EnumerateTranscriptFiles()
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.None
        };

        foreach (var baseDir in _searchDirectories)
        {

            if (!Directory.Exists(baseDir))
            {
                continue;
            }

            IEnumerable<string> files;

            try
            {
                files = Directory.EnumerateFiles(
                    baseDir,
                    "transcript.jsonl",
                    options);
            }
            catch
            {
                continue;
            }

            using var enumerator = files.GetEnumerator();

            while (true)
            {
                string file;

                try
                {

                    if (!enumerator.MoveNext())
                    {
                        break;
                    }

                    file = enumerator.Current;
                }
                catch
                {
                    break;
                }

                yield return file;
            }
        }
    }
}
