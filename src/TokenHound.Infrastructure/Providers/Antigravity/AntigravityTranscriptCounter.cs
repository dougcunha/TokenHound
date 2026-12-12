using System;
using System.Buffers;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TokenHound.Infrastructure.Providers.Antigravity;

/// <summary>
/// Parses JSONL in pooled character buffers so large model responses need no per-line string.
/// </summary>
internal static class AntigravityTranscriptCounter
{
    private const int BUFFER_SIZE = 16384;

    private readonly record struct StepEntry(string? source, DateTimeOffset? created_at);

    internal static async ValueTask<int> CountAsync(string path, DateOnly day, CancellationToken token)
    {

        using var reader = new StreamReader(OpenTranscript(path));
        var buffer = ArrayPool<char>.Shared.Rent(BUFFER_SIZE);

        var state = new LineState(day);

        try
        {

            while (true)
            {

                token.ThrowIfCancellationRequested();

                if (state.Pending == buffer.Length)
                    buffer = Grow(buffer);

                var read = await reader.ReadAsync(buffer.AsMemory(state.Pending), token).ConfigureAwait(false);

                if (read == 0)
                    return state.Count + CountTurn(buffer.AsSpan(0, state.Pending), day);

                state.Append(buffer, read);
            }
        }
        finally
        {

            ArrayPool<char>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static FileStream OpenTranscript(string path)
        => new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete
        );

    private static char[] Grow(char[] buffer)
    {

        var larger = ArrayPool<char>.Shared.Rent(checked(buffer.Length * 2));
        buffer.CopyTo(larger, 0);

        ArrayPool<char>.Shared.Return(buffer, clearArray: true);

        return larger;
    }

    private struct LineState(DateOnly day)
    {
        internal int Count { get; private set; }

        internal int Pending { get; private set; }

        internal void Append(char[] buffer, int read)
        {

            var hasLine = buffer.AsSpan(Pending, read).ContainsAny('\r', '\n');
            Pending += read;

            if (!hasLine)
                return;

            var remaining = buffer.AsSpan(0, Pending);
            int end;

            while ((end = remaining.IndexOfAny('\r', '\n')) >= 0)
            {

                Count += CountTurn(remaining[..end], day);
                remaining = remaining[(end + 1)..];
            }

            remaining.CopyTo(buffer);
            Pending = remaining.Length;
        }
    }

    private static int CountTurn(ReadOnlySpan<char> line, DateOnly day)
    {

        if (line.IsWhiteSpace())
            return 0;

        try
        {

            var step = JsonSerializer.Deserialize<StepEntry>(line);

            if (!string.Equals(step.source, "MODEL", StringComparison.OrdinalIgnoreCase) ||
                step.created_at is not { } created)
                return 0;

            return DateOnly.FromDateTime(created.LocalDateTime) == day ? 1 : 0;
        }
        catch (JsonException)
        {

            return 0;
        }
    }
}
