using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class ControlModuleVoltageDecodeTests
{
    [Fact]
    public void Decode_12_6V()
    {
        // 12.6 V = 12600 mV = 0x3138 → A=0x31, B=0x38
        var response = new ObdIIResponse(0x41, 0x42, [0x31, 0x38]);

        Assert.Equal(12.6, ObdIIProtocol.DecodeControlModuleVoltage(response), precision: 3);
    }

    [Fact]
    public void Decode_14_4V()
    {
        // 14.4 V = 14400 mV = 0x3840 → A=0x38, B=0x40
        var response = new ObdIIResponse(0x41, 0x42, [0x38, 0x40]);

        Assert.Equal(14.4, ObdIIProtocol.DecodeControlModuleVoltage(response), precision: 3);
    }

    [Fact]
    public void Decode_WrongPid_Throws()
    {
        var response = new ObdIIResponse(0x41, 0x0C, [0x31, 0x38]);

        Assert.Throws<ObdIIProtocolException>(() => ObdIIProtocol.DecodeControlModuleVoltage(response));
    }

    [Fact]
    public void Decode_NegativeResponse_Throws()
    {
        // 7F 01 31 = negative response, NRC 0x31 (request out of range)
        var response = new ObdIIResponse(0x7F, 0x01, [0x31]);

        Assert.Throws<ObdIIProtocolException>(() => ObdIIProtocol.DecodeControlModuleVoltage(response));
    }

    [Fact]
    public void Decode_TooFewDataBytes_Throws()
    {
        var response = new ObdIIResponse(0x41, 0x42, [0x31]);

        Assert.Throws<ObdIIProtocolException>(() => ObdIIProtocol.DecodeControlModuleVoltage(response));
    }

    [Fact]
    public void Decode_NullResponse_Throws()
    {
        Assert.Throws<ObdIIProtocolException>(() => ObdIIProtocol.DecodeControlModuleVoltage(null!));
    }
}
