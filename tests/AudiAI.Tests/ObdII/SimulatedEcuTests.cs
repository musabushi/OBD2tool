using System.Collections.Generic;
using AudiAI.Communication.Bridge;
using AudiAI.Core.Bridge;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class SimulatedEcuTests
{
    [Fact]
    public void Open_Connect_Write_Read_Mode01Pid_ReturnsResponse()
    {
        var ecu = new SimulatedPassThru(attached: true);

        var deviceId = ecu.Open(null);
        Assert.True(deviceId > 0);

        var channelId = ecu.Connect(deviceId, "iso15765", 500_000);
        Assert.True(channelId > 0);

        // Mode 01 PID 0x0C (engine RPM)
        var request = new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C);
        var written = ecu.WriteMsgs(channelId, ObdIIProtocol.Encode(request));
        Assert.Equal(2, written);

        var buffer = new byte[4096];
        var bytesRead = ecu.ReadMsgs(channelId, buffer, out var numMsgs, 1000);
        Assert.True(bytesRead > 0);
        Assert.Equal(1, numMsgs);

        var response = ObdIIProtocol.Decode(buffer[..bytesRead]);
        Assert.Equal(0x41, response.Mode); // 0x01 | 0x40
        Assert.Equal(0x0C, response.Pid);
        Assert.True(response.EchoesMode(0x01));
    }

    [Fact]
    public void ReadMode03_ConfirmedDtcs_ReturnsP0300()
    {
        var ecu = new SimulatedPassThru(attached: true);

        var deviceId = ecu.Open(null);
        var channelId = ecu.Connect(deviceId, "iso15765", 500_000);

        var request = new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00);
        ecu.WriteMsgs(channelId, ObdIIProtocol.Encode(request));

        var buffer = new byte[4096];
        var bytesRead = ecu.ReadMsgs(channelId, buffer, out var numMsgs, 1000);
        Assert.True(bytesRead > 0);
        Assert.Equal(1, numMsgs);

        var response = ObdIIProtocol.Decode(buffer[..bytesRead]);
        Assert.Equal(0x43, response.Mode); // 0x03 | 0x40

        var dtcs = new List<string>();
        var data = response.Data.ToArray();
        for (var i = 0; i + 2 < data.Length; i += 3)
        {
            dtcs.Add(ObdIIProtocol.DecodeDtc(data[i], data[i + 1]));
        }

        Assert.Contains("P0300", dtcs);
    }

    [Fact]
    public void ReadMode09_Vin_ReturnsVin()
    {
        var ecu = new SimulatedPassThru(attached: true);

        var deviceId = ecu.Open(null);
        var channelId = ecu.Connect(deviceId, "iso15765", 500_000);

        var request = new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02);
        ecu.WriteMsgs(channelId, ObdIIProtocol.Encode(request));

        var buffer = new byte[4096];
        var bytesRead = ecu.ReadMsgs(channelId, buffer, out var numMsgs, 1000);
        Assert.True(bytesRead > 0);
        Assert.Equal(1, numMsgs);

        var response = ObdIIProtocol.Decode(buffer[..bytesRead]);
        Assert.Equal(0x49, response.Mode); // 0x09 | 0x40

        var vin = System.Text.Encoding.ASCII.GetString(response.Data.ToArray());
        Assert.Equal("VIN123456789", vin);
    }

    [Fact]
    public void InvalidChannel_Throws()
    {
        var ecu = new SimulatedPassThru(attached: true);
        var buffer = new byte[10];

        Assert.Throws<PassThruException>(() =>
            ecu.ReadMsgs(999, buffer, out _, 1000));
    }

    [Fact]
    public void Write_Then_Read_NegativeResponse_ForUnsupportedMode()
    {
        var ecu = new SimulatedPassThru(attached: true);

        var deviceId = ecu.Open(null);
        var channelId = ecu.Connect(deviceId, "iso15765", 500_000);

        // Mode 0xFF is not supported
        var request = new ObdIIRequest(0xFF, 0x00);
        ecu.WriteMsgs(channelId, ObdIIProtocol.Encode(request));

        var buffer = new byte[4096];
        var bytesRead = ecu.ReadMsgs(channelId, buffer, out var numMsgs, 1000);
        Assert.True(bytesRead > 0);
        Assert.Equal(1, numMsgs);

        var response = ObdIIProtocol.Decode(buffer[..bytesRead]);
        Assert.Equal(0x7F, response.Mode); // Negative response
    }
}
