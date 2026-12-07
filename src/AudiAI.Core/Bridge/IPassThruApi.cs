namespace AudiAI.Core.Bridge;

/// <summary>
/// The J2534 surface the bridge exposes. It is intentionally limited to opening and closing a
/// device and a channel: no message is read or written, no filter is started and no IOCTL is
/// issued, so the bridge cannot change anything in a vehicle.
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
