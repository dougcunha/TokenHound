using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace TokenHound.Infrastructure.Providers.Antigravity;

/// <summary>
/// Tracks transcript paths while leaving write timestamps to the activity poll.
/// </summary>
internal sealed class AntigravityTranscriptIndex(TimeProvider clock) : IDisposable
{
    private static readonly TimeSpan RESCAN_INTERVAL = TimeSpan.FromMinutes(5);
    private readonly Dictionary<string, FileSystemWatcher> _watchers = [];
    private readonly Lock _gate = new();
    private string[] _paths = [];
    private DateTimeOffset _expires;
    private int _dirty = 1;
    private bool _disposed;

    internal string[] GetPaths(IReadOnlyList<string> roots, Func<IEnumerable<string>> scan)
    {

        lock (_gate)
        {

            ObjectDisposedException.ThrowIf(_disposed, this);

            foreach (var root in roots)
                UpdateWatcher(root);

            if (Interlocked.Exchange(ref _dirty, 0) == 0 && clock.GetUtcNow() < _expires)
                return _paths;

            // A change during enumeration must invalidate the next poll too.
            _expires = default;
            _paths = [.. scan()];
            _expires = clock.GetUtcNow() + RESCAN_INTERVAL;

            return _paths;
        }
    }

    private void UpdateWatcher(string root)
    {

        var exists = Directory.Exists(root);

        if (_watchers.TryGetValue(root, out var watcher))
        {

            if (exists && watcher.EnableRaisingEvents)
                return;

            watcher.Dispose();
            _watchers.Remove(root);
            Invalidate();
        }

        if (exists)
            StartWatcher(root);
    }

    private void StartWatcher(string root)
    {

        Invalidate();
        FileSystemWatcher? watcher = null;

        try
        {

            watcher = new FileSystemWatcher(root)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
            };
            watcher.Created += OnChange;
            watcher.Renamed += OnChange;
            watcher.Error += OnError;
            watcher.EnableRaisingEvents = true;
            _watchers.Add(root, watcher);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {

            // Retry discovery on every poll when notifications are unavailable.
            watcher?.Dispose();
        }
    }

    private void OnChange(object sender, FileSystemEventArgs args)
    {

        // Existing paths are checked on each poll. Only new files or moved trees need discovery.
        if (string.Equals(Path.GetFileName(args.Name), "transcript.jsonl", StringComparison.OrdinalIgnoreCase) ||
            Directory.Exists(args.FullPath))
            Invalidate();
    }

    private void OnError(object sender, ErrorEventArgs args)
        => Invalidate();

    private void Invalidate()
        => Interlocked.Exchange(ref _dirty, 1);

    /// <inheritdoc />
    public void Dispose()
    {

        lock (_gate)
        {

            _disposed = true;

            foreach (var watcher in _watchers.Values)
                watcher.Dispose();

            _watchers.Clear();
            _paths = [];
        }
    }
}
