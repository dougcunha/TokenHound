using AwesomeAssertions;
using System.Collections.Generic;
using System.Text;
using TokenHound.Infrastructure.Providers.Antigravity;
using Xunit;

namespace TokenHound.Infrastructure.Tests.Providers.Antigravity;

/// <summary>
/// Verifies Linux <c>/proc</c> command-line and listening-port parsing for Antigravity endpoint discovery.
/// </summary>
public sealed class LinuxProcEndpointDiscoveryTests
{
    /// <summary>
    /// Verifies NUL-separated <c>/proc/&lt;pid&gt;/cmdline</c> bytes are joined into a readable command line.
    /// </summary>
    [Fact]
    public void ParseCmdline_JoinsNullDelimitedArguments()
    {

        var raw = Encoding.UTF8.GetBytes("/usr/bin/language_server\0--csrf_token\0abc-123\0--port\0");

        var parsed = LinuxProcEndpointDiscovery.ParseCmdline(raw);

        parsed.Should().Be("/usr/bin/language_server --csrf_token abc-123 --port");
    }

    /// <summary>
    /// Verifies only TCP_LISTEN sockets (<c>0A</c>) owned by matching inodes are returned.
    /// </summary>
    [Fact]
    public void ParseListeningPorts_ExtractsMatchingListenSockets()
    {

        const string procNet = """
              sl  local_address rem_address   st tx_queue rx_queue tr tm->when retrnsmt   uid  timeout inode
               0: 0100007F:A8C0 00000000:0000 0A 00000000:00000000 00:00000000 00000000  1000        0 12345 1 00000000 100 0 0 10 0
               1: 0100007F:1F90 0100007F:C350 01 00000000:00000000 00:00000000 00000000  1000        0 12345 1 00000000 100 0 0 10 0
               2: 00000000000000000000000000000000:B3B0 00000000000000000000000000000000:0000 0A 00000000:00000000 00:00000000 00000000  1000        0 67890 1 00000000 100 0 0 10 0
               3: 0100007F:2328 00000000:0000 0A 00000000:00000000 00:00000000 00000000  1000        0 99999 1 00000000 100 0 0 10 0
            """;

        var inodes = new HashSet<string> { "12345", "67890" };

        var ports = LinuxProcEndpointDiscovery.ParseListeningPorts(procNet, inodes);

        ports.Should().Equal([43200, 46000]);
    }
}
