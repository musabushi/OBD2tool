using System.IO.Pipelines;
using System.Text;
using AudiAI.Communication.Bridge;
using AudiAI.Core.Bridge;
using Xunit;

namespace AudiAI.Tests;

public sealed class BridgeClientTests
{
    private sealed class Chain(BridgeClient client, Task serverTask) : IAsyncDisposable
    {
        public BridgeClient Client { get; } = client;

        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync();
            await serverTask;
        }
    }

    private static Chain CreateChain(IPassThruApi api, TimeSpan? timeout = null)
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
            timeout ?? TimeSpan.FromSeconds(5));

        return new Chain(client, server.RunAsync());
    }

    [Fact]
    public async Task Ping_RoundTripsAndReportsTheBackend()
    {
        await using var chain = CreateChain(new SimulatedPassThru());

        var result = await chain.Client.PingAsync();

        Assert.True(result.Pong);
        Assert.Equal(BridgeProtocol.Version, result.Protocol);
        Assert.Equal("simulator", result.Backend);
    }

    [Fact]
    public async Task OpenConnectDisconnectClose_RoundTrips()
    {
        await using var chain = CreateChain(new SimulatedPassThru());

        var device = await chain.Client.OpenAsync();
        var channel = await chain.Client.ConnectAsync(device, "iso15765", 500_000);
        await chain.Client.DisconnectAsync(device, channel);
        await chain.Client.CloseAsync(device);

        Assert.True(device > 0);
        Assert.True(channel > 0);
    }

    [Fact]
    public async Task UdsRequest_RoundTrips()
    {
        await using var chain = CreateChain(new SimulatedPassThru());
        var device = await chain.Client.OpenAsync();
        var channel = await chain.Client.ConnectAsync(device, "iso15765", 500_000);

        var result = await chain.Client.SendUdsRequestAsync(channel, [0x22, 0x00, 0xF1]);

        Assert.Equal("7F2201", result.Data);
    }

    [Fact]
    public async Task PassThruFailure_SurfacesAsBridgeExceptionWithJ2534Status()
    {
        await using var chain = CreateChain(new SimulatedPassThru(attached: false));

        var exception = await Assert.ThrowsAsync<BridgeException>(() => chain.Client.OpenAsync());

        Assert.Equal(BridgeErrorCodes.PassThruError, exception.Code);
        Assert.Equal(J2534Status.DeviceNotConnected, exception.J2534Status);
        Assert.Contains("ERR_DEVICE_NOT_CONNECTED", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SilentBridge_TimesOutInsteadOfHanging()
    {
        var pipe = new Pipe();
        await using var client = new BridgeClient(
            pipe.Reader.AsStream(),
            Stream.Null,
            TimeSpan.FromMilliseconds(150));

        var exception = await Assert.ThrowsAsync<BridgeException>(() => client.PingAsync());

        Assert.Equal(BridgeErrorCodes.Timeout, exception.Code);
    }

    [Fact]
    public async Task ClosedBridge_IsReportedAsUnavailable()
    {
        var pipe = new Pipe();
        await pipe.Writer.CompleteAsync();
        await using var client = new BridgeClient(
            pipe.Reader.AsStream(),
            Stream.Null,
            TimeSpan.FromSeconds(1));

        var exception = await Assert.ThrowsAsync<BridgeException>(() => client.PingAsync());

        Assert.Equal(BridgeErrorCodes.BridgeUnavailable, exception.Code);
    }

    [Fact]
    public async Task ResponseWithAnotherProtocolVersion_IsRejected()
    {
        var requests = new Pipe();
        var responses = new Pipe();
        await using var client = new BridgeClient(
            responses.Reader.AsStream(),
            requests.Writer.AsStream(),
            TimeSpan.FromSeconds(2));

        var responder = Task.Run(async () =>
        {
            var reader = new StreamReader(requests.Reader.AsStream(), Encoding.UTF8);
            await reader.ReadLineAsync();

            var writer = new StreamWriter(responses.Writer.AsStream(), new UTF8Encoding(false)) { AutoFlush = true };
            await writer.WriteLineAsync("""{"v":1,"id":1,"ok":true,"result":{}}""");
            await writer.FlushAsync();
        });

        var exception = await Assert.ThrowsAsync<BridgeException>(() => client.PingAsync());

        Assert.Equal(BridgeErrorCodes.InvalidResponse, exception.Code);
        await responder;
    }

    [Fact]
    public async Task ConcurrentRequests_AreSerialisedAndIdMatched()
    {
        await using var chain = CreateChain(new SimulatedPassThru());

        var results = await Task.WhenAll(
            chain.Client.PingAsync(),
            chain.Client.PingAsync(),
            chain.Client.PingAsync());

        Assert.All(results, result => Assert.True(result.Pong));
    }

    /// <summary>
    /// Opt-in check of the real process path. Set AUDIAI_BRIDGE32_EXE to the published
    /// <c>AudiAI.Bridge32.exe</c> to run it; a normal test run does not require the artifact.
    /// </summary>
    [Fact]
    public async Task PublishedBridge_AnswersOverARealProcess()
    {
        var executable = Environment.GetEnvironmentVariable("AUDIAI_BRIDGE32_EXE");
        if (string.IsNullOrWhiteSpace(executable))
        {
            return;
        }

        Assert.True(File.Exists(executable), $"AUDIAI_BRIDGE32_EXE points to a missing file: {executable}");

        await using var client = BridgeClient.StartProcess(
            executable,
            ["--bridge", "--simulate"],
            TimeSpan.FromSeconds(30));

        var ping = await client.PingAsync();
        var device = await client.OpenAsync("MongoosePro JLR");
        var channel = await client.ConnectAsync(device, "iso15765", 500_000);
        await client.DisconnectAsync(device, channel);
        await client.CloseAsync(device);

        Assert.Equal("simulator", ping.Backend);
        Assert.True(device > 0);
        Assert.True(channel > 0);
    }
}
