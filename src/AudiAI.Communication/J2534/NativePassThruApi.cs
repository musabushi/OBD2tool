using AudiAI.Core.Bridge;

namespace AudiAI.Communication.J2534;

/// <summary>
/// Thin, testable wrapper around an injected <see cref="IPassThruApi"/>. It exposes the
/// J2534-native surface ("j2534-native") and delegates every call to the backend.
/// WriteMsgs/ReadMsgs transport OBD-II request/response frames; nothing here writes to a
/// vehicle in a mutating sense (no Mode 04 clearDTC, no ECU programming, no actuator
/// activation).
/// </summary>
public sealed class NativePassThruApi : IPassThruApi
{
    private readonly IPassThruApi _inner;

    public NativePassThruApi(IPassThruApi inner) => _inner = inner;

    public string Name => "j2534-native";

    public int Open(string? deviceName) => _inner.Open(deviceName);

    public void Close(int deviceId) => _inner.Close(deviceId);

    public int Connect(int deviceId, string protocol, int baud) => _inner.Connect(deviceId, protocol, baud);

    public void Disconnect(int deviceId, int channelId) => _inner.Disconnect(deviceId, channelId);

    public int WriteMsgs(int channelId, byte[] data) => _inner.WriteMsgs(channelId, data);

    public int WriteMsgs(int channelId, byte[] data, int canId) => _inner.WriteMsgs(channelId, data, canId);

    public int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout)
        => _inner.ReadMsgs(channelId, buffer, out numMsgs, timeout);

    public int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout, int expectedResponseCanId)
        => _inner.ReadMsgs(channelId, buffer, out numMsgs, timeout, expectedResponseCanId);

    public int ReadBatteryMillivolts(int deviceId) => _inner.ReadBatteryMillivolts(deviceId);
}
