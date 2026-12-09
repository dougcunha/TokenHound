using AwesomeAssertions;
using System;
using System.IO;
using TokenHound.Infrastructure.Startup;
using Xunit;

namespace TokenHound.Infrastructure.Tests.Startup;

/// <summary>
/// Verifies XDG autostart <c>.desktop</c> lifecycle management for Linux.
/// </summary>
public sealed class XdgStartupLaunchServiceTests : IDisposable
{
    private readonly string _autostartDirectory = Path.Combine(Path.GetTempPath(), $"xdg_autostart_{Guid.NewGuid():N}");
    private readonly XdgStartupLaunchService _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="XdgStartupLaunchServiceTests"/> class.
    /// </summary>
    public XdgStartupLaunchServiceTests()
        => _service = new XdgStartupLaunchService(_autostartDirectory);

    /// <inheritdoc />
    public void Dispose()
    {

        if (Directory.Exists(_autostartDirectory))
            Directory.Delete(_autostartDirectory, recursive: true);
    }

    /// <summary>
    /// Verifies missing desktop entry reports disabled and Enable writes a valid enabled entry.
    /// </summary>
    [Fact]
    public void EnableAndDisable_ManageDesktopEntryState()
    {

        _service.IsEnabled().Should().BeFalse();

        _service.Enable("/usr/local/bin/TokenHound");

        _service.IsEnabled().Should().BeTrue();
        File.Exists(_service.DesktopFilePath).Should().BeTrue();
        File.ReadAllText(_service.DesktopFilePath).Should().Contain("Exec=\"/usr/local/bin/TokenHound\"");

        _service.Disable();

        _service.IsEnabled().Should().BeFalse();
        File.Exists(_service.DesktopFilePath).Should().BeFalse();
    }

    /// <summary>
    /// Verifies desktop entries marked <c>Hidden=true</c> report as disabled.
    /// </summary>
    [Fact]
    public void IsEnabled_WhenDesktopEntryMarkedHidden_ReturnsFalse()
    {

        Directory.CreateDirectory(_autostartDirectory);
        File.WriteAllText(
            _service.DesktopFilePath,
            "[Desktop Entry]\nType=Application\nExec=/usr/bin/tokenhound\nHidden=true\n"
        );

        _service.IsEnabled().Should().BeFalse();
    }
}
