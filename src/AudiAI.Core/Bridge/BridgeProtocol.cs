namespace AudiAI.Core.Bridge;

/// <summary>
/// Versioned protocol spoken between the 64-bit application and the 32-bit bridge over
/// stdin/stdout. One JSON object per line in each direction. Bump <see cref="Version"/>
/// whenever a change is not backwards compatible; both sides must agree on the number.
/// </summary>
public static class BridgeProtocol
{
    public const int Version = 3;
}

/// <summary>
/// The complete method surface of the bridge. Open/Close/Connect/Disconnect manage device
/// and channel lifetime. obdRequest transports OBD-II request/response frames on an open
/// channel; udsRequest does the same for read-only UDS payloads on a configurable CAN id.
/// batteryVoltage reads the adapter's own READ_VBATT measurement (read-only).
/// There is no filter, no mutating write and no programming surface (no Mode 04 clearDTC,
/// no ECU programming, no actuator activation) in this protocol.
/// </summary>
public static class BridgeMethods
{
    public const string Ping = "ping";
    public const string Open = "open";
    public const string Close = "close";
    public const string Connect = "connect";
    public const string Disconnect = "disconnect";
    public const string ObdRequest = "obdRequest";
    public const string UdsRequest = "udsRequest";
    public const string BatteryVoltage = "batteryVoltage";
}

/// <summary>Machine-readable error codes carried in a failed bridge response.</summary>
public static class BridgeErrorCodes
{
    public const string InvalidRequest = "InvalidRequest";
    public const string ProtocolVersion = "ProtocolVersion";
    public const string UnknownMethod = "UnknownMethod";
    public const string PassThruError = "PassThruError";
    public const string InternalError = "InternalError";
    public const string Timeout = "Timeout";
    public const string BridgeUnavailable = "BridgeUnavailable";
    public const string InvalidResponse = "InvalidResponse";
}

/// <summary>The documented SAE J2534-1 status codes that the bridge can return.</summary>
public static class J2534Status
{
    public const int NoError = 0x00;
    public const int NotSupported = 0x01;
    public const int InvalidChannelId = 0x02;
    public const int InvalidProtocolId = 0x03;
    public const int NullParameter = 0x04;
    public const int InvalidIoctlValue = 0x05;
    public const int InvalidFlags = 0x06;
    public const int Failed = 0x07;
    public const int DeviceNotConnected = 0x08;
    public const int Timeout = 0x09;
    public const int DeviceInUse = 0x0E;
    public const int BufferEmpty = 0x10;
    public const int InvalidBaudRate = 0x19;
    public const int InvalidDeviceId = 0x1A;
    public const int DriverNotLoaded = 0x1B;
    public const int InternalError = 0x1F;
}

public static class J2534StatusText
{
    /// <summary>Short documented name for a J2534 status code, used in logs and UI messages.</summary>
    public static string Describe(int status) => status switch
    {
        J2534Status.NoError => "STATUS_NOERROR",
        J2534Status.NotSupported => "ERR_NOT_SUPPORTED",
        0x02 => "ERR_INVALID_CHANNEL_ID",
        J2534Status.InvalidProtocolId => "ERR_INVALID_PROTOCOL_ID",
        J2534Status.NullParameter => "ERR_NULL_PARAMETER",
        J2534Status.InvalidIoctlValue => "ERR_INVALID_IOCTL_VALUE",
        J2534Status.InvalidFlags => "ERR_INVALID_FLAGS",
        J2534Status.Failed => "ERR_FAILED",
        J2534Status.DeviceNotConnected => "ERR_DEVICE_NOT_CONNECTED",
        J2534Status.Timeout => "ERR_TIMEOUT",
        0x0A => "ERR_INVALID_MSG",
        0x0B => "ERR_INVALID_TIME_INTERVAL",
        0x0C => "ERR_EXCEEDED_LIMIT",
        0x0D => "ERR_INVALID_MSG_ID",
        J2534Status.DeviceInUse => "ERR_DEVICE_IN_USE",
        0x0F => "ERR_INVALID_IOCTL_ID",
        J2534Status.BufferEmpty => "ERR_BUFFER_EMPTY",
        0x11 => "ERR_BUFFER_FULL",
        0x12 => "ERR_BUFFER_OVERFLOW",
        0x13 => "ERR_PIN_INVALID",
        0x14 => "ERR_CHANNEL_IN_USE",
        0x15 => "ERR_MSG_PROTOCOL_ID",
        0x16 => "ERR_INVALID_FILTER_ID",
        0x17 => "ERR_NO_FLOW_CONTROL",
        0x18 => "ERR_NOT_UNIQUE",
        J2534Status.InvalidBaudRate => "ERR_INVALID_BAUDRATE",
        J2534Status.InvalidDeviceId => "ERR_INVALID_DEVICE_ID",
        _ => $"UNKNOWN(0x{status:X2})"
    };
}