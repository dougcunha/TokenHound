using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TokenHound.Infrastructure.Providers.Antigravity;

/// <summary>
/// Discovers running Google Antigravity language server endpoints via Linux <c>/proc</c>.
/// </summary>
internal static class LinuxProcEndpointDiscovery
{
    private const string PROC_ROOT = "/proc";
    private const string SOCKET_PREFIX = "socket:[";
    private const string LISTEN_STATE_HEX = "0A";

    /// <summary>
    /// Enumerates candidate Antigravity processes and their command lines from <c>/proc</c>.
    /// </summary>
    /// <returns>Pairs of process ID and space-joined command line.</returns>
    public static IEnumerable<(int Pid, string CommandLine)> EnumerateLinuxProcesses()
    {

        if (!OperatingSystem.IsLinux() || !Directory.Exists(PROC_ROOT))
            yield break;

        IEnumerable<string> directories;

        try
        {

            directories = Directory.EnumerateDirectories(PROC_ROOT);
        }
        catch
        {

            yield break;
        }

        foreach (var entry in directories)
        {

            var name = Path.GetFileName(entry);

            if (!int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var pid))
                continue;

            var commandLine = TryReadCommandLine(entry);

            if (commandLine is not null && IsCandidateCommandLine(commandLine))
                yield return (pid, commandLine);
        }
    }

    /// <summary>
    /// Resolves listening TCP ports owned by <paramref name="targetPid"/> on Linux.
    /// </summary>
    /// <param name="targetPid">Target process identifier.</param>
    /// <returns>Listening port numbers.</returns>
    public static IReadOnlyList<int> ResolveListeningPortsForPid(int targetPid)
    {

        if (!OperatingSystem.IsLinux() || targetPid <= 0)
            return [];

        var socketInodes = ReadSocketInodes(targetPid);

        if (socketInodes.Count == 0)
            return [];

        var ports = new SortedSet<int>();
        CollectPortsFromProcNet("/proc/net/tcp", socketInodes, ports);
        CollectPortsFromProcNet("/proc/net/tcp6", socketInodes, ports);

        return [.. ports];
    }

    internal static string ParseCmdline(byte[] rawBytes)
    {

        if (rawBytes.Length == 0)
            return string.Empty;

        var parts = new List<string>();
        var start = 0;

        for (var index = 0; index <= rawBytes.Length; index++)
        {

            if (index < rawBytes.Length && rawBytes[index] != 0)
                continue;

            if (index > start)
                parts.Add(Encoding.UTF8.GetString(rawBytes, start, index - start));

            start = index + 1;
        }

        return string.Join(' ', parts);
    }

    internal static IReadOnlyList<int> ParseListeningPorts(
        string procNetContent,
        IReadOnlySet<string> socketInodes)
    {

        if (string.IsNullOrWhiteSpace(procNetContent) || socketInodes.Count == 0)
            return [];

        var ports = new SortedSet<int>();

        foreach (var line in procNetContent.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {

            if (TryExtractListeningPort(line, socketInodes, out var port))
                ports.Add(port);
        }

        return [.. ports];
    }

    private static string? TryReadCommandLine(string procPidDirectory)
    {

        try
        {

            var rawBytes = File.ReadAllBytes(Path.Combine(procPidDirectory, "cmdline"));

            return ParseCmdline(rawBytes);
        }
        catch
        {

            return null;
        }
    }

    private static bool IsCandidateCommandLine(string commandLine)
        => commandLine.Contains("language_server", StringComparison.OrdinalIgnoreCase)
            || commandLine.Contains("agy", StringComparison.OrdinalIgnoreCase)
            || commandLine.Contains("antigravity", StringComparison.OrdinalIgnoreCase)
            || commandLine.Contains("--csrf_token", StringComparison.OrdinalIgnoreCase);

    private static HashSet<string> ReadSocketInodes(int pid)
    {

        var inodes = new HashSet<string>(StringComparer.Ordinal);
        var fdDirectory = Path.Combine(PROC_ROOT, pid.ToString(CultureInfo.InvariantCulture), "fd");

        if (!Directory.Exists(fdDirectory))
            return inodes;

        try
        {

            foreach (var fdPath in Directory.EnumerateFiles(fdDirectory))
                TryCollectSocketInode(fdPath, inodes);
        }
        catch
        {

            // Process exited or denied /proc/<pid>/fd access.
        }

        return inodes;
    }

    private static void TryCollectSocketInode(string fdPath, HashSet<string> inodes)
    {

        try
        {

            var target = File.ResolveLinkTarget(fdPath, returnFinalTarget: false)?.FullName
                ?? new FileInfo(fdPath).LinkTarget;

            if (string.IsNullOrEmpty(target) || !target.StartsWith(SOCKET_PREFIX, StringComparison.Ordinal))
                return;

            var endIndex = target.IndexOf(']', SOCKET_PREFIX.Length);

            if (endIndex > SOCKET_PREFIX.Length)
                inodes.Add(target[SOCKET_PREFIX.Length..endIndex]);
        }
        catch
        {

            // Ignore transient fd disappearance.
        }
    }

    private static void CollectPortsFromProcNet(
        string procNetPath,
        IReadOnlySet<string> socketInodes,
        SortedSet<int> ports)
    {

        try
        {

            if (!File.Exists(procNetPath))
                return;

            var content = File.ReadAllText(procNetPath);

            foreach (var port in ParseListeningPorts(content, socketInodes))
                ports.Add(port);
        }
        catch
        {

            // Ignore missing or restricted /proc/net files.
        }
    }

    private static bool TryExtractListeningPort(
        string line,
        IReadOnlySet<string> socketInodes,
        out int port)
    {

        port = 0;

        var fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (fields.Length < 10)
            return false;

        if (!string.Equals(fields[3], LISTEN_STATE_HEX, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!socketInodes.Contains(fields[9]))
            return false;

        var colonIndex = fields[1].LastIndexOf(':');

        if (colonIndex < 0 || colonIndex + 1 >= fields[1].Length)
            return false;

        return int.TryParse(
            fields[1][(colonIndex + 1)..],
            NumberStyles.HexNumber,
            CultureInfo.InvariantCulture,
            out port
        ) && port > 0;
    }
}
