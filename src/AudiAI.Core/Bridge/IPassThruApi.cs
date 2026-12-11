namespace AudiAI.Core.Bridge;

/// <summary>
/// The J2534 surface the bridge exposes. Open/Close/Connect/Disconnect manage device and
/// channel lifetime. WriteMsgs/ReadMsgs transport OBD-II request/response frames on an open
/// channel. Nothing here writes to a vehicle in a mutating sense (no Mode 04 clearDTC, no
/// ECU programming, no actuator activation) — WriteMsgs only sends an OBD-II request frame
/// and ReadMsgs only reads the ECU's response.
/// </summary>
/// <remarks>
/// Implementations may throw <see cref="PassThruException"/> using the documented SAE J2534-1
/// status codes in <see cref="J2534Status"/>. Anything else is reported as an internal error.
/// </remarks>
public interface IPassThruApi
{
    /// <summary>Backend name shown in <c>ping</c> responses, for example "simulator".</summary>
    string Name { get; }

    /// <summary>Opens a device and returns its identifier.</summary>
    int Open(string? deviceName);

    void Close(int deviceId);

    /// <summary>Opens a protocol channel on an already opened device.</summary>
    int Connect(int deviceId, string protocol, int baud);

    void Disconnect(int deviceId, int channelId);

    /// <summary>Writes an OBD-II request frame on an open channel.</summary>
    /// <returns>Number of bytes written.</returns>
    int WriteMsgs(int channelId, byte[] data);

    /// <summary>Writes a read-only UDS request frame on <paramref name="canId"/>.</summary>
    /// <returns>Number of bytes written.</returns>
    int WriteMsgs(int channelId, byte[] data, int canId) => WriteMsgs(channelId, data);

    /// <summary>Reads OBD-II response frames from an open channel.</summary>
    /// <returns>Number of messages read into <paramref name="buffer"/>.</returns>
    int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout);

    /// <summary>
    /// Reads response frames for a UDS request sent on <paramref name="canId"/>: only frames
    /// from <paramref name="expectedResponseCanId"/> are accepted.
    /// </summary>
    /// <returns>Number of messages read into <paramref name="buffer"/>.</returns>
    int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout, int expectedResponseCanId)
        => ReadMsgs(channelId, buffer, out numMsgs, timeout);

    /// <summary>
    /// Read-only battery voltage on the vehicle connector, measured by the adapter itself
    /// (J2534 IOCTL READ_VBATT). Returns millivolts; it never sends anything to the vehicle.
    /// </summary>
    int ReadBatteryMillivolts(int deviceId);
}

/// <summary>A driver-reported failure with its documented J2534 status code.</summary>
public sealed class PassThruException : Exception
{
    public PassThruException(int status, string message) : base(message) => Status = status;

    public int Status { get; }

    public string StatusText => J2534StatusText.Describe(Status);
}

/// <summary>A failure returned by the bridge; <see cref="Code"/> is a <see cref="BridgeErrorCodes"/> value.</summary>
public sealed class BridgeException : Exception
{
    public BridgeException(string code, string message, int? j2534Status = null) : base(message)
    {
        Code = code;
        J2534Status = j2534Status;
    }

    public string Code { get; }

    public int? J2534Status { get; }
}
