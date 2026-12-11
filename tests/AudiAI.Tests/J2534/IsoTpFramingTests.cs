using System;
using AudiAI.Communication.J2534;
using Xunit;

namespace AudiAI.Tests.J2534;

public sealed class IsoTpFramingTests
{
    [Fact]
    public void BuildRequest_PrefixesCanIdAndSingleFrameLength()
    {
        var frame = IsoTpFraming.BuildRequest([0x01, 0x00]);

        Assert.Equal(new byte[] { 0x00, 0x00, 0x07, 0xE0, 0x02, 0x01, 0x00 }, frame);
    }

    [Fact]
    public void BuildRequest_UsesSuppliedCanId()
    {
        var engine = IsoTpFraming.BuildRequest([0x22, 0xF1, 0x90], 0x7E0);
        var gearbox = IsoTpFraming.BuildRequest([0x22, 0xF1, 0x90], IsoTpFraming.ObdRequestId + 1);

        Assert.Equal(new byte[] { 0x00, 0x00, 0x07, 0xE0, 0x03, 0x22, 0xF1, 0x90 }, engine);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x07, 0xE1, 0x03, 0x22, 0xF1, 0x90 }, gearbox);
    }

    [Fact]
    public void IsResponseId_RequiresExactResponseId()
    {
        Assert.True(IsoTpFraming.IsResponseId(0x7E8, 0x7E8));
        Assert.True(IsoTpFraming.IsResponseId(0x7E9, 0x7E9));
        Assert.False(IsoTpFraming.IsResponseId(0x7E9, 0x7E8));
        Assert.False(IsoTpFraming.IsResponseId(0x7E0, 0x7E8));
    }

    [Fact]
    public void BuildRequest_RejectsOversizedPayload()
    {
        Assert.Throws<ArgumentException>(() => IsoTpFraming.BuildRequest(new byte[8]));
    }

    [Fact]
    public void BuildRequest_RejectsEmptyPayload()
    {
        Assert.Throws<ArgumentException>(() => IsoTpFraming.BuildRequest(Array.Empty<byte>()));
    }

    [Fact]
    public void Parse_ReadsSingleFramePayload()
    {
        var frame = IsoTpFraming.Parse([0x00, 0x00, 0x07, 0xE8, 0x03, 0x41, 0x0D, 0x00]);

        Assert.Equal(0x7E8, frame.CanId);
        Assert.Equal(IsoTpFrameType.Single, frame.Type);
        Assert.Equal(new byte[] { 0x41, 0x0D, 0x00 }, frame.Payload);
    }

    [Fact]
    public void Parse_ReadsFirstFrameLength()
    {
        var frame = IsoTpFraming.Parse([0x00, 0x00, 0x07, 0xE8, 0x10, 0x14, 0x49, 0x02]);

        Assert.Equal(IsoTpFrameType.First, frame.Type);
        Assert.Equal(0x14, frame.TotalLength);
        Assert.Equal(new byte[] { 0x49, 0x02 }, frame.Payload);
    }

    [Fact]
    public void Parse_RejectsTooShortMessage()
    {
        Assert.Throws<FormatException>(() => IsoTpFraming.Parse([0x00, 0x00, 0x07]));
    }

    [Fact]
    public void IsObdResponseId_AcceptsEcuAnswerRangeOnly()
    {
        Assert.True(IsoTpFraming.IsObdResponseId(0x7E8));
        Assert.True(IsoTpFraming.IsObdResponseId(0x7EF));
        Assert.False(IsoTpFraming.IsObdResponseId(0x7DF));
        Assert.False(IsoTpFraming.IsObdResponseId(0x7E0));
        Assert.False(IsoTpFraming.IsObdResponseId(IsoTpFraming.ObdRequestId));
    }

    [Fact]
    public void Assembler_CompletesSingleFrame()
    {
        var assembler = new IsoTpMessageAssembler();

        var completed = assembler.TryAppend(
            IsoTpFraming.Parse([0x00, 0x00, 0x07, 0xE8, 0x02, 0x41, 0x05]),
            out var payload);

        Assert.True(completed);
        Assert.Equal(new byte[] { 0x41, 0x05 }, payload);
    }

    [Fact]
    public void Assembler_JoinsMultiFrameVin()
    {
        var assembler = new IsoTpMessageAssembler();

        // 20-byte Mode 09 PID 02 answer: 49 02 01 + 17 VIN characters.
        var vin = "WAUZZZ8P07A123456"u8.ToArray();
        var message = new byte[20];
        message[0] = 0x49;
        message[1] = 0x02;
        message[2] = 0x01;
        vin.CopyTo(message, 3);

        var first = assembler.TryAppend(
            new IsoTpFrame(0x7E8, IsoTpFrameType.First, message[..6], message.Length),
            out _);
        Assert.False(first);

        var second = assembler.TryAppend(
            new IsoTpFrame(0x7E8, IsoTpFrameType.Consecutive, message[6..14], 0),
            out _);
        Assert.False(second);

        var third = assembler.TryAppend(
            new IsoTpFrame(0x7E8, IsoTpFrameType.Consecutive, message[14..], 0),
            out var payload);

        Assert.True(third);
        Assert.Equal(message, payload);
    }

    [Fact]
    public void Assembler_IgnoresConsecutiveFrameWithoutFirstFrame()
    {
        var assembler = new IsoTpMessageAssembler();

        var completed = assembler.TryAppend(
            new IsoTpFrame(0x7E8, IsoTpFrameType.Consecutive, [0x01, 0x02], 0),
            out _);

        Assert.False(completed);
    }
}
