using System.Text.Json;
using AudiAI.Communication.Bridge;
using AudiAI.Core.Bridge;
using Moq;
using Xunit;

namespace AudiAI.Tests;

public sealed class BridgeServerTests
{
    private static BridgeResponse Handle(BridgeServer server, string json) => server.Handle(json);

    private static string Json(int id, string method, object? parameters = null, int version = BridgeProtocol.Version) =>
        JsonSerializer.Serialize(
            new { v = version, id, method, @params = parameters },
            BridgeJson.Options);

    private static BridgeServer Server(SimulatedPassThru? api = null) =>
        new(api ?? new SimulatedPassThru(), TextReader.Null, TextWriter.Null);

    private static int DeviceId(BridgeResponse response) =>
        response.Result!.Value.GetProperty("deviceId").GetInt32();

    private static int ChannelId(BridgeResponse response) =>
        response.Result!.Value.GetProperty("channelId").GetInt32();

    [Fact]
    public void Ping_ReportsProtocolVersionAndBackend()
    {
        var response = Handle(Server(), Json(1, "ping"));

        Assert.True(response.Ok);
        Assert.Equal(1, response.Id);
        Assert.Equal(BridgeProtocol.Version, response.Result!.Value.GetProperty("protocol").GetInt32());
        Assert.Equal("simulator", response.Result.Value.GetProperty("backend").GetString());
    }

    [Fact]
    public void Open_ReturnsADeviceId()
    {
        var response = Handle(Server(), Json(2, "open", new { }));

        Assert.True(response.Ok);
        Assert.True(DeviceId(response) > 0);
    }

    [Fact]
    public void BatteryVoltage_ReturnsMillivoltsOnAnOpenDevice()
    {
        var server = Server();
        var deviceId = DeviceId(Handle(server, Json(10, "open", new { })));

        var response = Handle(server, Json(11, "batteryVoltage", new { deviceId }));

        Assert.True(response.Ok);
        Assert.Equal(12_640, response.Result!.Value.GetProperty("millivolts").GetInt32());
        Assert.Equal(12.64, response.Result!.Value.GetProperty("volts").GetDouble(), precision: 2);
    }

    [Fact]
    public void BatteryVoltage_OnAnUnknownDevice_ReturnsInvalidDeviceId()
    {
        var response = Handle(Server(), Json(12, "batteryVoltage", new { deviceId = 99 }));

        Assert.False(response.Ok);
        Assert.Equal(0x1A, response.Error!.J2534Status);
    }

    [Fact]
    public void Open_WithoutAnAttachedAdapter_ReturnsDeviceNotConnected()
    {
        var server = Server(new SimulatedPassThru(attached: false));

        var response = Handle(server, Json(3, "open", new { }));

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.PassThruError, response.Error!.Code);
        Assert.Equal(8, response.Error.J2534Status);
        Assert.Contains("ERR_DEVICE_NOT_CONNECTED", response.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Connect_OnAnUnknownDevice_ReturnsInvalidDeviceId()
    {
        var response = Handle(Server(),
            Json(4, "connect", new { deviceId = 99, protocol = "iso15765", baud = 500000 }));

        Assert.False(response.Ok);
        Assert.Equal(0x1A, response.Error!.J2534Status);
    }

    [Fact]
    public void Connect_WithAnUnsupportedProtocol_ReturnsInvalidProtocolId()
    {
        var server = Server();
        var open = DeviceId(Handle(server, Json(5, "open", new { })));

        var response = Handle(server,
            Json(6, "connect", new { deviceId = open, protocol = "kline", baud = 500000 }));

        Assert.False(response.Ok);
        Assert.Equal(0x03, response.Error!.J2534Status);
    }

    [Fact]
    public void Connect_WithAnUnsupportedBaudRate_ReturnsInvalidBaudRate()
    {
        var server = Server();
        var open = DeviceId(Handle(server, Json(7, "open", new { })));

        var response = Handle(server,
            Json(8, "connect", new { deviceId = open, protocol = "iso15765", baud = 115200 }));

        Assert.False(response.Ok);
        Assert.Equal(0x19, response.Error!.J2534Status);
    }

    [Fact]
    public void ConnectAndDisconnect_ReturnAChannelAndRejectReuse()
    {
        var server = Server();
        var open = DeviceId(Handle(server, Json(9, "open", new { })));

        var connected = Handle(server,
            Json(10, "connect", new { deviceId = open, protocol = "iso15765", baud = 500000 }));
        Assert.True(connected.Ok);
        var channel = ChannelId(connected);

        var disconnected = Handle(server,
            Json(11, "disconnect", new { deviceId = open, channelId = channel }));
        Assert.True(disconnected.Ok);

        var again = Handle(server,
            Json(12, "disconnect", new { deviceId = open, channelId = channel }));
        Assert.False(again.Ok);
        Assert.Equal(0x02, again.Error!.J2534Status);
    }

    [Fact]
    public void Close_OnAnUnknownDevice_ReturnsInvalidDeviceId()
    {
        var response = Handle(Server(), Json(13, "close", new { deviceId = 42 }));

        Assert.False(response.Ok);
        Assert.Equal(0x1A, response.Error!.J2534Status);
    }

    [Fact]
    public void BridgeProtocol_IsVersionThree() => Assert.Equal(3, BridgeProtocol.Version);

    [Fact]
    public void UdsRequestParams_DefaultCanIdAndTimeoutAreNull()
    {
        var parameters = new UdsRequestParams(7, "22F190");

        Assert.Equal(7, parameters.ChannelId);
        Assert.Equal("22F190", parameters.Data);
        Assert.Null(parameters.CanId);
        Assert.Null(parameters.TimeoutMs);
    }

    [Fact]
    public void UnknownMethod_IsRejected()
    {
        var response = Handle(Server(), Json(14, "write", new { }));

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.UnknownMethod, response.Error!.Code);
    }

    [Fact]
    public void UnsupportedProtocolVersion_IsRejected()
    {
        var response = Handle(Server(), Json(15, "ping", version: 1));

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.ProtocolVersion, response.Error!.Code);
    }

    [Fact]
    public void UdsRequest_InvalidHex_IsRejected()
    {
        var response = Handle(Server(), Json(23, "udsRequest", new { channelId = 1, data = "ZZ" }));

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.InvalidRequest, response.Error!.Code);
    }

    [Theory]
    [InlineData("obdRequest", "0400")]
    [InlineData("obdRequest", "0800")]
    [InlineData("obdRequest", "01")]
    [InlineData("obdRequest", "010C00")]
    [InlineData("obdRequest", "0301")]
    [InlineData("udsRequest", "2EF19000")]
    [InlineData("udsRequest", "1903FF")]
    [InlineData("udsRequest", "22F1")]
    [InlineData("udsRequest", "22F19000")]
    public void DiagnosticRequest_RejectsUnsupportedPayloadBeforeCallingDriver(string method, string data)
    {
        var api = new Mock<IPassThruApi>(MockBehavior.Strict);
        var server = new BridgeServer(api.Object, TextReader.Null, TextWriter.Null);

        var response = Handle(server, Json(31, method, new { channelId = 1, data }));

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.InvalidRequest, response.Error!.Code);
        api.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("010C")]
    [InlineData("020C")]
    [InlineData("020C00")]
    [InlineData("03")]
    [InlineData("0300")]
    [InlineData("07")]
    [InlineData("0700")]
    [InlineData("0902")]
    public void ObdRequest_ForwardsSupportedReadPayload(string data)
    {
        var api = new Mock<IPassThruApi>();
        var server = new BridgeServer(api.Object, TextReader.Null, TextWriter.Null);
        var bytes = Convert.FromHexString(data);

        var response = Handle(server, Json(32, "obdRequest", new { channelId = 1, data }));

        Assert.True(response.Ok);
        api.Verify(driver => driver.WriteMsgs(1, It.Is<byte[]>(payload => payload.SequenceEqual(bytes))), Times.Once);
    }

    [Theory]
    [InlineData("22F190")]
    [InlineData("1902FF")]
    public void UdsRequest_ForwardsSupportedReadPayload(string data)
    {
        var api = new Mock<IPassThruApi>();
        var server = new BridgeServer(api.Object, TextReader.Null, TextWriter.Null);
        var bytes = Convert.FromHexString(data);

        var response = Handle(server, Json(33, "udsRequest", new { channelId = 1, data, canId = 0x7E1 }));

        Assert.True(response.Ok);
        api.Verify(driver => driver.WriteMsgs(1, It.Is<byte[]>(payload => payload.SequenceEqual(bytes)), 0x7E1), Times.Once);
    }

    [Fact]
    public void UdsRequest_MissingData_IsRejected()
    {
        var response = Handle(Server(), Json(24, "udsRequest", new { channelId = 1 }));

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.InvalidRequest, response.Error!.Code);
    }

    [Fact]
    public void UdsRequest_ReadsVinFromSimulator()
    {
        var server = Server();
        var open = DeviceId(Handle(server, Json(28, "open", new { })));
        var channel = ChannelId(Handle(server,
            Json(29, "connect", new { deviceId = open, protocol = "iso15765", baud = 500000 })));

        var response = Handle(server, Json(30, "udsRequest", new { channelId = channel, data = "22F190" }));

        Assert.True(response.Ok);
        Assert.Equal(
            "62F190" + Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes("WAUZZZ8P37A123456")),
            response.Result!.Value.GetProperty("data").GetString());
    }

    [Fact]
    public void UdsRequest_IsRoutedWithCanIdAndReturnsEcuPayload()
    {
        var server = Server();
        var open = DeviceId(Handle(server, Json(25, "open", new { })));
        var channel = ChannelId(Handle(server,
            Json(26, "connect", new { deviceId = open, protocol = "iso15765", baud = 500000 })));

        var response = Handle(server,
            Json(27, "udsRequest", new { channelId = channel, data = "2200F1", canId = 0x7E1 }));

        Assert.True(response.Ok);
        Assert.Equal("7F2231", response.Result!.Value.GetProperty("data").GetString());
    }

    [Fact]
    public void MissingParameters_AreRejected()
    {
        var response = Handle(Server(), Json(16, "connect"));

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.InvalidRequest, response.Error!.Code);
    }

    [Fact]
    public async Task MalformedJson_DoesNotStopTheLoop()
    {
        var output = new StringWriter();
        var server = new BridgeServer(new SimulatedPassThru(), new StringReader("not json\n" + Json(17, "ping")), output);

        await server.RunAsync();

        var lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);

        var first = JsonSerializer.Deserialize<BridgeResponse>(lines[0], BridgeJson.Options)!;
        Assert.Equal(BridgeErrorCodes.InvalidRequest, first.Error!.Code);

        var second = JsonSerializer.Deserialize<BridgeResponse>(lines[1], BridgeJson.Options)!;
        Assert.True(second.Ok);
    }

    [Fact]
    public void Server_NeverExposesVehicleWrites()
    {
        foreach (var method in new[] { "writemsg", "ioctl", "startmsgfilter", "clearDtc", "securityAccess" })
        {
            var response = Handle(Server(), Json(18, method, new { }));

            Assert.False(response.Ok);
            Assert.Equal(BridgeErrorCodes.UnknownMethod, response.Error!.Code);
        }
    }
}
