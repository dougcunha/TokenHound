namespace TokenHound.Infrastructure.Providers.Codex;

internal static class CodexExecutable
{
    private const string WINDOWS_EXECUTABLE_NAME = "codex.exe";
    private const string UNIX_EXECUTABLE_NAME = "codex";

    internal static string? Find(
        string? localAppDataDirectory,
        string? programFilesDirectory,
        string? userProfileDirectory,
        string? pathEnvironment)
        => Find(
            localAppDataDirectory,
            programFilesDirectory,
            userProfileDirectory,
            pathEnvironment,
            OperatingSystem.IsWindows()
        );

    internal static string? Find(
        string? localAppDataDirectory,
        string? programFilesDirectory,
        string? userProfileDirectory,
        string? pathEnvironment,
        bool isWindows)
    {

        var executableName = isWindows ? WINDOWS_EXECUTABLE_NAME : UNIX_EXECUTABLE_NAME;
        var profile = userProfileDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidates = isWindows
            ? GetWindowsCandidates(
                localAppDataDirectory,
                programFilesDirectory,
                profile,
                executableName
            )
            : GetUnixCandidates(profile, executableName);

        return candidates.FirstOrDefault(File.Exists)
            ?? FindOnPath(pathEnvironment ?? Environment.GetEnvironmentVariable("PATH"), executableName);
    }

    private static string[] GetWindowsCandidates(
        string? localAppDataDirectory,
        string? programFilesDirectory,
        string profile,
        string executableName)
    {

        var local = localAppDataDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programs = programFilesDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        return
        [
            Path.Combine(local, Path.Combine("Programs", "ChatGPT", "resources"), executableName),
            Path.Combine(programs, Path.Combine("ChatGPT", "resources"), executableName),
            Path.Combine(profile, Path.Combine(".codex", "bin"), executableName)
        ];
    }

    private static string[] GetUnixCandidates(string profile, string executableName)
        =>
        [
            Path.Combine(profile, Path.Combine(".codex", "bin"), executableName),
            Path.Combine(profile, Path.Combine(".local", "bin"), executableName),
            Path.Combine("/usr/local/bin", executableName),
            Path.Combine("/usr/bin", executableName)
        ];

    private static string? FindOnPath(string? path, string executableName)
    {

        if (string.IsNullOrWhiteSpace(path))
            return null;

        return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(directory => Path.Combine(directory, executableName))
            .FirstOrDefault(File.Exists);
    }
}
