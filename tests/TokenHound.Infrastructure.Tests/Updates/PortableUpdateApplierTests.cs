using AwesomeAssertions;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using TokenHound.Infrastructure.Updates;
using Xunit;

namespace TokenHound.Infrastructure.Tests.Updates;

/// <summary>
/// Verifies the portable swap, rollback, and post-update cleanup on real files in a temporary folder (TC-14).
/// </summary>
public sealed class PortableUpdateApplierTests : IDisposable
{
    private const string EXE = "TokenHound.App.exe";

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"portable_apply_test_{Guid.NewGuid():N}");
    private readonly string _appDirectory;
    private readonly string _updatesDirectory;
    private readonly List<ProcessStartInfo> _started = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="PortableUpdateApplierTests"/> class with an installed "old" version.
    /// </summary>
    public PortableUpdateApplierTests()
    {

        _appDirectory = Path.Combine(_root, "app");
        _updatesDirectory = Path.Combine(_root, "updates");
        Directory.CreateDirectory(_appDirectory);
        Directory.CreateDirectory(_updatesDirectory);
        File.WriteAllText(Path.Combine(_appDirectory, EXE), "old exe");
        File.WriteAllText(Path.Combine(_appDirectory, "appsettings.json"), "old settings");
    }

    /// <inheritdoc />
    public void Dispose()
    {

        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    /// <summary>
    /// Verifies that a successful apply swaps files, keeps the previous ones as .old, journals them, and starts the new exe with --updated.
    /// </summary>
    [Fact]
    public void Apply_Success_SwapsFilesAndStartsUpdatedExecutable()
    {

        var zip = CreateZip(("TokenHound.App.exe", "new exe"), ("appsettings.json", "new settings"), ("runtimes/win/native.dll", "native"));
        var journal = new UpdateSwapJournal(_updatesDirectory);

        CreateApplier(journal, started: true).Apply(zip, _appDirectory, EXE);

        Read(EXE).Should().Be("new exe");
        Read(EXE + UpdateSwapJournal.OLD_SUFFIX).Should().Be("old exe");
        Read("runtimes/win/native.dll").Should().Be("native");
        journal.Read()!.Files.Should().HaveCount(3);
        _started.Single().FileName.Should().Be(Path.Combine(_appDirectory, EXE));
        _started.Single().ArgumentList.Should().Equal(PortableUpdateApplier.UPDATED_ARGUMENT);
        Directory.Exists(Path.Combine(_updatesDirectory, "staging")).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a failed start restores every original file, removes added ones, and deletes the journal.
    /// </summary>
    [Fact]
    public void Apply_WhenStartFails_RestoresPreviousVersion()
    {

        var zip = CreateZip(("TokenHound.App.exe", "new exe"), ("appsettings.json", "new settings"), ("extra.dll", "added"));
        var journal = new UpdateSwapJournal(_updatesDirectory);

        var act = () => CreateApplier(journal, started: false).Apply(zip, _appDirectory, EXE);

        act.Should().Throw<UpdateApplyException>();
        Read(EXE).Should().Be("old exe");
        Read("appsettings.json").Should().Be("old settings");
        File.Exists(Path.Combine(_appDirectory, "extra.dll")).Should().BeFalse();
        Directory.GetFiles(_appDirectory, "*" + UpdateSwapJournal.OLD_SUFFIX).Should().BeEmpty();
        journal.Read().Should().BeNull();
    }

    /// <summary>
    /// Verifies that an archive without the executable is refused before any file changes.
    /// </summary>
    [Fact]
    public void Apply_WhenArchiveLacksExecutable_LeavesFilesUntouched()
    {

        var zip = CreateZip(("appsettings.json", "new settings"));
        var journal = new UpdateSwapJournal(_updatesDirectory);

        var act = () => CreateApplier(journal, started: true).Apply(zip, _appDirectory, EXE);

        act.Should().Throw<UpdateApplyException>();
        Read("appsettings.json").Should().Be("old settings");
        _started.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that cleanup deletes only the journaled .old files, removes the journal, and is idempotent.
    /// </summary>
    [Fact]
    public void CleanupAfterUpdate_DeletesJournaledOldFilesOnce()
    {

        var zip = CreateZip(("TokenHound.App.exe", "new exe"), ("appsettings.json", "new settings"));
        var journal = new UpdateSwapJournal(_updatesDirectory);
        CreateApplier(journal, started: true).Apply(zip, _appDirectory, EXE);
        File.WriteAllText(Path.Combine(_appDirectory, "user-notes.old"), "not ours");

        var first = journal.CleanupAfterUpdate();
        var second = journal.CleanupAfterUpdate();

        first.Should().Be(2);
        second.Should().Be(0);
        journal.Read().Should().BeNull();
        File.Exists(Path.Combine(_appDirectory, "user-notes.old")).Should().BeTrue();
    }

    /// <summary>
    /// Verifies that a Linux <c>.tar.gz</c> archive swaps files, preserves executable permissions, and launches the wrapper with <c>--updated</c>.
    /// </summary>
    [Fact]
    public void Apply_TarGzSuccess_SwapsFilesSetsExecuteAndStartsUpdatedWrapper()
    {

        const string launcher = "tokenhound";
        const string hostBinary = "TokenHound.App.Linux";

        File.WriteAllText(Path.Combine(_appDirectory, launcher), "old launcher");
        File.WriteAllText(Path.Combine(_appDirectory, hostBinary), "old binary");

        var archive = CreateTarGz(
            ("./tokenhound", "new launcher"),
            ("./TokenHound.App.Linux", "new binary"),
            ("./appsettings.json", "new settings"),
            ("./Assets/tokenhound.png", "png")
        );
        var journal = new UpdateSwapJournal(_updatesDirectory);

        CreateApplier(journal, started: true).Apply(archive, _appDirectory, launcher);

        Read(launcher).Should().Be("new launcher");
        Read(launcher + UpdateSwapJournal.OLD_SUFFIX).Should().Be("old launcher");
        Read(hostBinary).Should().Be("new binary");
        Read("Assets/tokenhound.png").Should().Be("png");
        journal.Read()!.Files.Should().HaveCount(4);
        _started.Single().FileName.Should().Be(Path.Combine(_appDirectory, launcher));
        _started.Single().ArgumentList.Should().Equal(PortableUpdateApplier.UPDATED_ARGUMENT);

        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(Path.Combine(_appDirectory, launcher)).Should().HaveFlag(UnixFileMode.UserExecute);
            File.GetUnixFileMode(Path.Combine(_appDirectory, hostBinary)).Should().HaveFlag(UnixFileMode.UserExecute);
        }
    }

    /// <summary>
    /// Verifies that a failed start after extracting a <c>.tar.gz</c> rolls back all swapped files and removes added ones.
    /// </summary>
    [Fact]
    public void Apply_TarGzWhenStartFails_RestoresPreviousVersion()
    {

        const string launcher = "tokenhound";
        File.WriteAllText(Path.Combine(_appDirectory, launcher), "old launcher");

        var archive = CreateTarGz(("./tokenhound", "new launcher"), ("./appsettings.json", "new settings"), ("./extra.so", "added"));
        var journal = new UpdateSwapJournal(_updatesDirectory);

        var act = () => CreateApplier(journal, started: false).Apply(archive, _appDirectory, launcher);

        act.Should().Throw<UpdateApplyException>();
        Read(launcher).Should().Be("old launcher");
        Read("appsettings.json").Should().Be("old settings");
        File.Exists(Path.Combine(_appDirectory, "extra.so")).Should().BeFalse();
        journal.Read().Should().BeNull();
    }

    private PortableUpdateApplier CreateApplier(UpdateSwapJournal journal, bool started)
        => new(journal, info =>
        {
            _started.Add(info);

            return started;
        });

    private string CreateZip(params (string Path, string Content)[] entries)
    {

        var zipPath = Path.Combine(_updatesDirectory, "TokenHound-1.4.0-win-x64-fxdependent.zip");
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);

        foreach (var (entryPath, content) in entries)
        {
            using var writer = new StreamWriter(archive.CreateEntry(entryPath).Open());
            writer.Write(content);
        }

        return zipPath;
    }

    private string CreateTarGz(params (string Path, string Content)[] entries)
    {

        var tarGzPath = Path.Combine(_updatesDirectory, "TokenHound-0.2.1-linux-x64-fxdependent.tar.gz");
        using var fileStream = File.Create(tarGzPath);
        using var gzipStream = new GZipStream(fileStream, CompressionMode.Compress);
        using var writer = new TarWriter(gzipStream, TarEntryFormat.Pax);

        foreach (var (entryPath, content) in entries)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            using var data = new MemoryStream(bytes);
            var entry = new PaxTarEntry(TarEntryType.RegularFile, entryPath)
            {
                DataStream = data,
                Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead
            };

            writer.WriteEntry(entry);
        }

        return tarGzPath;
    }

    private string Read(string relativePath)
        => File.ReadAllText(Path.Combine(_appDirectory, relativePath));
}
