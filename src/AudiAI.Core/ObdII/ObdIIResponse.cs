namespace AudiAI.Core.ObdII;

/// <summary>A single OBD-II request with a mode and, when applicable, a PID and data.</summary>
public sealed record ObdIIRequest(byte Mode, byte Pid, IReadOnlyList<byte> Data)
{
    public ObdIIRequest(byte mode) : this(mode, 0) => HasPid = false;

    public ObdIIRequest(byte mode, byte pid) : this(mode, pid, Array.Empty<byte>()) { }

    public bool HasPid { get; private init; } = true;

    /// <summary>Serialises the request to the raw bytes that go on the wire.</summary>
    public byte[] ToBytes()
    {
        var bytes = new List<byte> { Mode };
        if (HasPid)
        {
            bytes.Add(Pid);
        }
        bytes.AddRange(Data);
        return bytes.ToArray();
    }
}

/// <summary>Decoded OBD-II response with service-dependent header fields.</summary>
public sealed record ObdIIResponse(byte Mode, byte Pid, IReadOnlyList<byte> Data)
{
    /// <summary>For ISO 15765-4 DTC responses, the validated count of two-byte codes in Data.</summary>
    public byte? DtcCount { get; init; }

    /// <summary>
    /// Physical CAN identifier of the ECU that supplied this response, when the transport exposes it.
    /// PID support and values must stay bound to this responder.
    /// </summary>
    public int? ResponderCanId { get; init; }

    /// <summary>True when the response echoes the requested mode.</summary>
    /// <remarks>Response mode byte = requested mode | 0x40, so mask with 0x3F to extract the service ID.</remarks>
    public bool EchoesMode(byte requestedMode) => (Mode & 0x3F) == requestedMode;
}

public enum DiagnosticReadFailure
{
    None,
    TransportError,
    Timeout,
    NoResponse,
    InvalidResponse,
    Unsupported,
    NegativeResponse,
    Cancelled
}

/// <summary>Result of an OBD-II read operation.</summary>
public sealed record ObdIIResult(bool Success, ObdIIResponse? Response, string Message)
{
    public DiagnosticReadFailure Failure { get; init; }

    public static ObdIIResult Ok(ObdIIResponse response) => new(true, response, string.Empty);
    public static ObdIIResult Failed(string message) => Failed(message, DiagnosticReadFailure.TransportError);
    public static ObdIIResult Failed(string message, DiagnosticReadFailure failure) => new(false, null, message) { Failure = failure };
    public static ObdIIResult NotSupported(string message) => Failed(message, DiagnosticReadFailure.Unsupported);
    public static ObdIIResult Faked(string message) => new(false, null, message);
}
