using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class ObdIIProtocolTests
{
    [Fact]
    public void Encode_Decode_RoundTrip()
    {
        var request = new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C, [0x01, 0x02]);
        var bytes = ObdIIProtocol.Encode(request);
        Assert.Equal([0x01, 0x0C, 0x01, 0x02], bytes);

        var response = ObdIIProtocol.Decode(bytes);
        Assert.Equal(0x01, response.Mode);
        Assert.Equal(0x0C, response.Pid);
        Assert.Equal([0x01, 0x02], response.Data.ToArray());
        Assert.True(response.EchoesMode(0x01));
    }

    [Fact]
    public void EncodeHex_DecodeHex_RoundTrip()
    {
        var request = new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00);
        var hex = ObdIIProtocol.EncodeHex(request);
        Assert.Equal("0300", hex);

        var response = ObdIIProtocol.DecodeHex(hex);
        Assert.Equal(0x03, response.Mode);
        Assert.Equal(0x00, response.Pid);
    }

    [Fact]
    public void Decode_TooShort_Throws()
    {
        Assert.Throws<ObdIIProtocolException>(() => ObdIIProtocol.Decode([0x01]));
        Assert.Throws<ObdIIProtocolException>(() => ObdIIProtocol.Decode([]));
    }

    [Fact]
    public void DecodePidValue_ScaleOffset()
    {
        // raw = 0x0B2B = 2859, scale = 0.25 => 714.75 rpm
        var value = ObdIIProtocol.DecodePidValue([0x0B, 0x2B], 0.25, 0);
        Assert.Equal(714.75, value, 2);

        // raw = 0x5A = 90, scale=1, offset=-40 => 50°C
        var temp = ObdIIProtocol.DecodePidValue([0x5A], 1, -40);
        Assert.Equal(50, temp);
    }

    [Fact]
    public void DecodeDtc_KnownCodes()
    {
        // P0300: type P(00), digits 0,3,0,0 → high=0x03, low=0x00
        Assert.Equal("P0300", ObdIIProtocol.DecodeDtc(0x03, 0x00));

        // P1234: type P(00), digits 1,2,3,4 → high=0x12, low=0x34
        Assert.Equal("P1234", ObdIIProtocol.DecodeDtc(0x12, 0x34));

        // C1234: type C(01), digits 1,2,3,4 → high=0x52, low=0x34
        Assert.Equal("C1234", ObdIIProtocol.DecodeDtc(0x52, 0x34));
    }

    [Fact]
    public void EncodeVin_Ascii()
    {
        var bytes = ObdIIProtocol.EncodeVin("VIN123");
        Assert.Equal("VIN123", System.Text.Encoding.ASCII.GetString(bytes));
    }
}
