using AudiAI.Communication.Pdu;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.Pdu;

public sealed class KwpIdentificationParserTests
{
    private static readonly KwpResponseEvidence Evidence =
        new("VW TP2.0", 1, 0x4017, 42, 1, TimeSpan.FromMilliseconds(187), DateTimeOffset.UnixEpoch);

    // Only the three confirmed non-unique fields and protocol header are taken from the qualified layout.
    internal static byte[] QualifiedPayload()
    {
        var data = new byte[48];
        data[0] = 0x5A;
        data[1] = 0x9B;
        "06A906033EH"u8.CopyTo(data.AsSpan(2));
        "9429"u8.CopyTo(data.AsSpan(14));
        "SIMOS71"u8.CopyTo(data.AsSpan(28));
        data[47] = 0xA7;
        return data;
    }

    [Fact]
    public void ReadsOnlyQualifiedFieldsAndPreservesOpaqueBytes()
    {
        var payload = QualifiedPayload();
        var result = KwpIdentificationParser.Parse(payload, Evidence);

        Assert.True(result.Success);
        Assert.Equal(new KwpEcuIdentification("06A906033EH", "SIMOS71", "9429"), result.Identification);
        Assert.Same(Evidence, result.Evidence);
        Assert.Equal(payload, result.Payload.ToArray());
    }

    [Theory]
    [InlineData(0, 0x61)]
    [InlineData(1, 0x90)]
    public void RejectsWrongPositiveServiceOrIdentifier(int offset, byte value)
    {
        var payload = QualifiedPayload();
        payload[offset] = value;
        var result = KwpIdentificationParser.Parse(payload, Evidence);

        Assert.Equal(DiagnosticReadFailure.InvalidResponse, result.Failure);
        Assert.Null(result.Identification);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(47)]
    public void RejectsTruncatedRecords(int length)
    {
        var result = KwpIdentificationParser.Parse(QualifiedPayload()[..length], Evidence);

        Assert.Equal(DiagnosticReadFailure.InvalidResponse, result.Failure);
        Assert.Null(result.Identification);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(14)]
    [InlineData(28)]
    public void UnknownVariantRetainsCorrelatedPayloadWithoutAnIdentity(int offset)
    {
        var payload = QualifiedPayload();
        payload[offset] = 0xFF;
        var result = KwpIdentificationParser.Parse(payload, Evidence);

        Assert.Equal(DiagnosticReadFailure.Unsupported, result.Failure);
        Assert.Same(Evidence, result.Evidence);
        Assert.Null(result.Identification);
        Assert.Equal(payload, result.Payload.ToArray());
    }

    [Fact]
    public void UnknownRecordLengthIsNotDecoded()
    {
        byte[] payload = [.. QualifiedPayload(), 0x00];
        var result = KwpIdentificationParser.Parse(payload, Evidence);
        Assert.Equal(DiagnosticReadFailure.Unsupported, result.Failure);
        Assert.Null(result.Identification);
    }
}
