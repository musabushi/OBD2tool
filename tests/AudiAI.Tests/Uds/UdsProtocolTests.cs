using AudiAI.Core.Uds;
using Xunit;

namespace AudiAI.Tests.Uds;

public sealed class UdsProtocolTests
{
    [Fact]
    public void EncodeReadDataByIdentifier_UsesService22AndBigEndianDid()
    {
        Assert.Equal(new byte[] { 0x22, 0xF1, 0x90 }, UdsProtocol.EncodeReadDataByIdentifier(0xF190));
        Assert.Equal(new byte[] { 0x22, 0x12, 0x34 }, UdsProtocol.EncodeReadDataByIdentifier(0x1234));
    }

    [Fact]
    public void EncodeReadDtcByStatusMask_Uses1902AndMask()
    {
        Assert.Equal(new byte[] { 0x19, 0x02, 0xFF }, UdsProtocol.EncodeReadDtcByStatusMask(0xFF));
        Assert.Equal(new byte[] { 0x19, 0x02, 0x08 }, UdsProtocol.EncodeReadDtcByStatusMask(0x08));
    }

    [Theory]
    [InlineData(new byte[] { 0x22, 0xF1, 0x90 }, true)]
    [InlineData(new byte[] { 0x19, 0x02, 0xFF }, true)]
    [InlineData(new byte[] { 0x10, 0x03 }, false)]
    [InlineData(new byte[] { 0x14, 0xFF, 0xFF, 0xFF }, false)]
    [InlineData(new byte[] { 0x27, 0x01 }, false)]
    [InlineData(new byte[] { 0x2E, 0xF1, 0x90, 0x01 }, false)]
    [InlineData(new byte[] { 0x31, 0x01, 0x02, 0x03 }, false)]
    [InlineData(new byte[] { 0x19, 0x04 }, false)]
    [InlineData(new byte[] { 0x22 }, false)]
    public void IsReadOnlyRequest_OnlyAccepts22And1902(byte[] payload, bool expected)
    {
        Assert.Equal(expected, UdsProtocol.IsReadOnlyRequest(payload));
    }

    [Fact]
    public void TryParseNegative_ExtractsServiceAndNrc()
    {
        Assert.True(UdsProtocol.TryParseNegative([0x7F, 0x22, 0x31], out var service, out var nrc));
        Assert.Equal(0x22, service);
        Assert.Equal(0x31, nrc);
    }

    [Fact]
    public void TryParseNegative_RejectsPositiveResponse()
    {
        Assert.False(UdsProtocol.TryParseNegative([0x62, 0xF1, 0x90], out _, out _));
        Assert.False(UdsProtocol.TryParseNegative([0x7F, 0x22], out _, out _));
    }

    [Theory]
    [InlineData(0x11, "serviceNotSupported")]
    [InlineData(0x12, "subFunctionNotSupported")]
    [InlineData(0x22, "conditionsNotCorrect")]
    [InlineData(0x31, "requestOutOfRange")]
    public void NrcText_DescribesKnownCodes(byte nrc, string expected)
    {
        Assert.Equal(expected, UdsProtocol.NrcText(nrc));
    }

    [Fact]
    public void NrcText_FallsBackToHex()
    {
        Assert.Equal("NRC 0x7E", UdsProtocol.NrcText(0x7E));
    }
}
