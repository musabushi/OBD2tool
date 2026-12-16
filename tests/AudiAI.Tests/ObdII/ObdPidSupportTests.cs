using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class ObdPidSupportTests
{
    [Theory]
    [InlineData(0x01)]
    [InlineData(0x05)]
    [InlineData(0x0C)]
    [InlineData(0x1F)]
    public void Supports_ReadsFirstBlockBitsMostSignificantFirst(byte pid)
    {
        // Real Mode 01 PID 00 answer from a petrol ECU (BE 1F A8 13).
        Assert.True(ObdPidSupport.Supports(new byte[] { 0xBE, 0x1F, 0xA8, 0x13 }, pid));
    }

    [Fact]
    public void Supports_BlockPid0x40_MapsToLastBitOfPid0x20Block()
    {
        // PID 0x40 is bit 0 of the fourth byte in the 0x20 block, not bit 2 of the third byte.
        Assert.True(ObdPidSupport.Supports(new byte[] { 0x00, 0x00, 0x00, 0x01 }, 0x40));
        Assert.False(ObdPidSupport.Supports(new byte[] { 0x00, 0x00, 0x04, 0x00 }, 0x40));
    }

    [Fact]
    public void Supports_ControlModuleVoltage_ComesFromPid0x40Block()
    {
        Assert.True(ObdPidSupport.Supports(new byte[] { 0x40, 0x00, 0x00, 0x00 }, 0x42));
        Assert.False(ObdPidSupport.Supports(new byte[] { 0x80, 0x00, 0x00, 0x00 }, 0x42));
    }

    [Theory]
    [InlineData(0x00)]
    [InlineData(0x20)]
    [InlineData(0x40)]
    [InlineData(0x60)]
    public void BlockPidFor_ReturnsTheAdvertisingBlock(byte pid)
    {
        Assert.Equal(pid, ObdPidSupport.BlockPidFor((byte)(pid + 1)));
    }

    [Theory]
    [InlineData(0x01)]
    [InlineData(0x21)]
    [InlineData(0x41)]
    [InlineData(0x61)]
    public void BlockPidFor_CoversEveryBlockBoundary(byte pid)
    {
        Assert.Equal((byte)(pid - 1), ObdPidSupport.BlockPidFor(pid));
    }

    [Fact]
    public void Supports_ShortBitmap_FailsClosed()
    {
        Assert.False(ObdPidSupport.Supports(new byte[] { 0xFF, 0xFF, 0xFF }, 0x01));
    }

    [Fact]
    public void Supports_OutsideBitmapRange_IsFalse()
    {
        Assert.False(ObdPidSupport.Supports(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }, 0x00));
        Assert.True(ObdPidSupport.Supports(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }, 0x81));
    }

    [Fact]
    public void BlockPidFor_OutsideRange_Throws()
    {
        Assert.Throws<ObdIIProtocolException>(() => ObdPidSupport.BlockPidFor(0x00));
        Assert.Equal(0x80, ObdPidSupport.BlockPidFor(0x81));
        Assert.Equal(0xE0, ObdPidSupport.BlockPidFor(0xFF));
    }
}
