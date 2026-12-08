using System.Net;
using System.Net.Sockets;
using System.Threading;
using AudiAI.Communication.Sessions;
using Xunit;

namespace AudiAI.Tests.Sessions;

public sealed class Vas6154DiagnosticSessionTests
{
    [Fact]
    public async Task Session_DoIpUnreachable_ThrowsClearError()
    {
        var session = new Vas6154DiagnosticSession("192.168.255.255", 13400);
        var ex = await Assert.ThrowsAsync<SocketException>(() => session.OpenAsync(CancellationToken.None));
        Assert.False(session.IsOpen);
    }

    [Fact]
    public async Task Session_OpenAndCloseAgainstFakeTcp_RoundTrips()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        await using var session = new Vas6154DiagnosticSession("127.0.0.1", port);
        var result = await session.OpenAsync(CancellationToken.None);
        Assert.True(result.Success);
        Assert.True(session.IsOpen);
        await session.CloseAsync(CancellationToken.None);
        Assert.False(session.IsOpen);
    }
}
