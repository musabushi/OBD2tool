namespace AudiAI.Core.Uds;

/// <summary>
/// Encoding/decoding for the two read-only UDS services this tool uses:
/// <c>0x22 ReadDataByIdentifier</c> and <c>0x19 0x02 ReadDtcByStatusMask</c>.
/// No write/control/session service is ever encoded here.
/// </summary>
public static class UdsProtocol
{
    public const byte ReadDataByIdentifier = 0x22;
    public const byte ReadDtcInformation = 0x19;
    public const byte ReportDtcByStatusMask = 0x02;
    public const byte NegativeResponse = 0x7F;

    /// <summary>Encodes <c>22 &lt;DID high&gt; &lt;DID low&gt;</c>.</summary>
    public static byte[] EncodeReadDataByIdentifier(ushort did) =>
        [ReadDataByIdentifier, (byte)(did >> 8), (byte)did];

    /// <summary>Encodes <c>19 02 &lt;status mask&gt;</c>.</summary>
    public static byte[] EncodeReadDtcByStatusMask(byte mask) =>
        [ReadDtcInformation, ReportDtcByStatusMask, mask];

    /// <summary>
    /// True only for a well-formed read request. Anything else — session control, clearDTC,
    /// security access, write, routine control — is refused locally and never sent.
    /// </summary>
    public static bool IsReadOnlyRequest(ReadOnlySpan<byte> payload) =>
        (payload.Length == 3 && payload[0] == ReadDataByIdentifier) ||
        (payload.Length == 3 && payload[0] == ReadDtcInformation && payload[1] == ReportDtcByStatusMask);

    /// <summary>True when <paramref name="payload"/> is a UDS negative response <c>7F svc NRC</c>.</summary>
    public static bool TryParseNegative(byte[] payload, out byte service, out byte nrc)
    {
        if (payload is { Length: >= 3 } && payload[0] == NegativeResponse)
        {
            service = payload[1];
            nrc = payload[2];
            return true;
        }

        service = 0;
        nrc = 0;
        return false;
    }

    /// <summary>Human-readable ISO 14229 negative response code.</summary>
    public static string NrcText(byte nrc) => nrc switch
    {
        0x10 => "generalReject",
        0x11 => "serviceNotSupported",
        0x12 => "subFunctionNotSupported",
        0x13 => "incorrectMessageLengthOrInvalidFormat",
        0x21 => "busyRepeatRequest",
        0x22 => "conditionsNotCorrect",
        0x24 => "requestSequenceError",
        0x31 => "requestOutOfRange",
        0x33 => "securityAccessDenied",
        0x72 => "generalProgrammingFailure",
        0x78 => "requestCorrectlyReceivedResponsePending",
        _ => $"NRC 0x{nrc:X2}",
    };
}
