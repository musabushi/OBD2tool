namespace AudiAI.Core.ObdII;

/// <summary>A single OBD-II request frame: mode byte, PID byte, optional data bytes.</summary>
public sealed record ObdIIRequest(byte Mode, byte Pid, IReadOnlyList<byte> Data)
{
    public ObdIIRequest(byte mode, byte pid) : this(mode, pid, Array.Empty<byte>()) { }

    /// <summary>Serialises the request to the raw bytes that go on the wire.</summary>
    public byte[] ToBytes()
    {
        var bytes = new List<byte> { Mode, Pid };
        bytes.AddRange(Data);
        return bytes.ToArray();
    }
}

/// <summary>A single OBD-II response frame: first byte is mode | 0x40, second is PID, then data.</summary>
public sealed record ObdIIResponse(byte Mode, byte Pid, IReadOnlyList<byte> Data)
{
    /// <summary>True when the response echoes the requested mode.</summary>
    /// <remarks>Response mode byte = requested mode | 0x40, so mask with 0x3F to extract the service ID.</remarks>
    public bool EchoesMode(byte requestedMode) => (Mode & 0x3F) == requestedMode;
}

/// <summary>Result of an OBD-II read operation.</summary>
public sealed record ObdIIResult(bool Success, ObdIIResponse? Response, string Message)
{
    public static ObdIIResult Ok(ObdIIResponse response) => new(true, response, string.Empty);
    public static ObdIIResult Failed(string message) => new(false, null, message);
    public static ObdIIResult NotSupported(string message) => new(false, null, message);
    public static ObdIIResult Faked(string message) => new(false, null, message);
}
