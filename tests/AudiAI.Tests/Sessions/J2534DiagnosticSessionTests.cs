using System.IO.Pipelines;
using System.Text;
using System.Threading;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Bridge;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests.Sessions;

public sealed class J2534DiagnosticSessionTests
{
    private sealed class Chain : IAsyncDisposable
    {
        public BridgeClient Client { get; }

        public J2534DiagnosticSession Session { get; }

        private readonly Task _server;

        public Chain(BridgeClient client, J2534DiagnosticSession session, Task server)
        {
            Client = client;
            Session = session;
            _server = server;
        }

        public async ValueTask DisposeAsync()
        {
            await Session.DisposeAsync().ConfigureAwait(false);
            await Client.DisposeAsync().ConfigureAwait(false);
            await _server.ConfigureAwait(false);
        }
    }

    private static Chain CreateChain(IPassThruApi api)
    {
        var toServer = new Pipe();
        var toClient = new Pipe();

        var server = new BridgeServer(
            api,
            new StreamReader(toServer.Reader.AsStream(), Encoding.UTF8),
            new StreamWriter(toClient.Writer.AsStream(), new UTF8Encoding(false)) { AutoFlush = true });

        var client = new BridgeClient(
            toClient.Reader.AsStream(),
            toServer.Writer.AsStream(),
            TimeSpan.FromSeconds(5));

        var session = new J2534DiagnosticSession(client);
        return new Chain(client, session, server.RunAsync());
    }

    [Fact]
    public async Task OpenAndCloseRoundTrips()
    {
        await using var chain = CreateChain(new SimulatedPassThru());

        var opened = await chain.Session.OpenAsync();
        Assert.True(opened.Success);
        Assert.True(chain.Session.IsOpen);

        var closed = await chain.Session.CloseAsync();
        Assert.True(closed.Success);
        Assert.False(chain.Session.IsOpen);
    }

    [Fact]
    public async Task OpenOpensAChannelSoObdRequestsCanBeSent()
    {
        await using var chain = CreateChain(new SimulatedPassThru());
        await chain.Session.OpenAsync();

        var result = await chain.Session.SendObdRequestAsync(
            new AudiAI.Core.ObdII.ObdIIRequest(AudiAI.Core.ObdII.ObdIIMode.ShowCurrentData, 0x0D));

        Assert.True(result.Success, result.Message);
        Assert.NotNull(result.Response);
        Assert.Equal(0x0D, result.Response!.Pid);
    }

    [Fact]
    public async Task UdsRequest_ReadsVinFromSimulator()
    {
        await using var chain = CreateChain(new SimulatedPassThru());
        await chain.Session.OpenAsync();

        var result = await chain.Session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.True(result.Success, result.Message);
        Assert.Equal(0x62, result.Data[0]);
        Assert.Equal(
            "WAUZZZ8P37A123456",
            System.Text.Encoding.ASCII.GetString(result.Data.Skip(3).ToArray()));
    }

    [Fact]
    public async Task UdsRequest_NegativeResponse_KeepsNrcBytes()
    {
        await using var chain = CreateChain(new SimulatedPassThru());
        await chain.Session.OpenAsync();

        var result = await chain.Session.SendUdsRequestAsync(0x7E0, [0x22, 0x12, 0x34]);

        Assert.False(result.Success);
        Assert.Equal(new byte[] { 0x7F, 0x22, 0x31 }, result.Data);
        Assert.Contains("requestOutOfRange", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpenFailsPropagatesBridgeException()
    {
        await using var chain = CreateChain(new SimulatedPassThru(attached: false));

        var exception = await Assert.ThrowsAsync<BridgeException>(
            () => chain.Session.OpenAsync());

        Assert.Equal(BridgeErrorCodes.PassThruError, exception.Code);
        Assert.Equal(J2534Status.DeviceNotConnected, exception.J2534Status);
        Assert.False(chain.Session.IsOpen);
    }

    [Fact]
    public async Task DisposeDisposesClient()
    {
        await using var chain = CreateChain(new SimulatedPassThru());
        await chain.Session.OpenAsync();

        await chain.Session.DisposeAsync();

        var exception = await Assert.ThrowsAsync<ObjectDisposedException>(
            () => chain.Client.PingAsync());
        Assert.Equal("AudiAI.Communication.Bridge.BridgeClient", exception.ObjectName);
    }
}
