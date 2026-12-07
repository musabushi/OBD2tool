using AudiAI.Core.Bridge;

namespace AudiAI.Communication.J2534;

/// <summary>
/// Thin, testable wrapper around an injected <see cref="IPassThruApi"/>. It exposes the
/// J2534-native surface ("j2534-native") and delegates every call to the backend.
/// No message, filter or IOCTL methods are part of this surface; the bridge protocol
/// stays read-only.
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
}
