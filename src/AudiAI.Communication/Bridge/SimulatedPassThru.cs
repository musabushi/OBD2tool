using AudiAI.Core.Bridge;

namespace AudiAI.Communication.Bridge;

/// <summary>
/// In-memory J2534 stand-in. It follows the documented state machine and error codes so the
/// protocol, the bridge and the application can be exercised end to end without a vehicle,
/// a driver or a cable. It never touches hardware and never claims to.
/// </summary>
public sealed class SimulatedPassThru : IPassThruApi
{
    private static readonly HashSet<string> SupportedProtocols =
        new(StringComparer.OrdinalIgnoreCase) { "iso15765", "iso9141" };

    private static readonly HashSet<int> SupportedBaudRates = [250_000, 500_000];

    private readonly bool _attached;
    private readonly HashSet<int> _devices = [];
    private readonly Dictionary<int, int> _channels = [];
    private int _nextDeviceId;
    private int _nextChannelId;

    public SimulatedPassThru(bool attached = true) => _attached = attached;

    public string Name => "simulator";

    public int Open(string? deviceName)
    {
        if (!_attached)
        {
            throw new PassThruException(J2534Status.DeviceNotConnected, "No simulated adapter is attached.");
        }

        var deviceId = ++_nextDeviceId;
        _devices.Add(deviceId);
        return deviceId;
    }

    public void Close(int deviceId)
    {
        if (!_devices.Remove(deviceId))
        {
            throw new PassThruException(J2534Status.InvalidDeviceId, $"Device {deviceId} is not open.");
        }

        foreach (var channel in _channels.Where(pair => pair.Value == deviceId).Select(pair => pair.Key).ToArray())
        {
            _channels.Remove(channel);
        }
    }

    public int Connect(int deviceId, string protocol, int baud)
    {
        if (!_devices.Contains(deviceId))
        {
            throw new PassThruException(J2534Status.InvalidDeviceId, $"Device {deviceId} is not open.");
        }

        if (!SupportedProtocols.Contains(protocol))
        {
            throw new PassThruException(J2534Status.InvalidProtocolId, $"Protocol '{protocol}' is not simulated.");
        }

        if (!SupportedBaudRates.Contains(baud))
        {
            throw new PassThruException(J2534Status.InvalidBaudRate, $"Baud rate {baud} is not simulated.");
        }

        var channelId = ++_nextChannelId;
        _channels[channelId] = deviceId;
        return channelId;
    }

    public void Disconnect(int deviceId, int channelId)
    {
        if (!_channels.TryGetValue(channelId, out var owner) || owner != deviceId)
        {
            throw new PassThruException(
                J2534Status.InvalidChannelId,
                $"Channel {channelId} is not open on device {deviceId}.");
        }

        _channels.Remove(channelId);
    }
}
