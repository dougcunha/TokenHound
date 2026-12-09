using AwesomeAssertions;
using System;
using System.IO;
using TokenHound.Infrastructure.Providers.Codex;
using Xunit;

namespace TokenHound.Infrastructure.Tests.Providers.Codex;

/// <summary>
/// Verifies Linux <c>codex</c> binary resolution across profile and PATH directories.
/// </summary>
public sealed class CodexExecutableLinuxTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"codex_linux_{Guid.NewGuid():N}");

    /// <inheritdoc />
    public void Dispose()
    {

        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    /// <summary>
    /// Verifies <c>~/.codex/bin/codex</c> is found when running in Unix mode.
    /// </summary>
    [Fact]
    public void Find_UnixProfileBin_ReturnsCodexBinary()
    {

        var profile = Path.Combine(_root, "home");
        var binDir = Path.Combine(profile, ".codex", "bin");
        Directory.CreateDirectory(binDir);
        var expected = Path.Combine(binDir, "codex");
        File.WriteAllBytes(expected, []);

        var actual = CodexExecutable.Find(
            Path.Combine(_root, "local"),
            Path.Combine(_root, "programs"),
            profile,
            string.Empty,
            isWindows: false
        );

        actual.Should().Be(expected);
    }

    /// <summary>
    /// Verifies fallback to <c>PATH</c> locates <c>codex</c> in Unix mode.
    /// </summary>
    [Fact]
    public void Find_UnixPathDirectory_ReturnsCodexBinary()
    {

        var pathDir = Path.Combine(_root, "custom-bin");
        Directory.CreateDirectory(pathDir);
        var expected = Path.Combine(pathDir, "codex");
        File.WriteAllBytes(expected, []);

        var actual = CodexExecutable.Find(
            Path.Combine(_root, "local"),
            Path.Combine(_root, "programs"),
            Path.Combine(_root, "empty-home"),
            pathDir,
            isWindows: false
        );

        actual.Should().Be(expected);
    }
}
