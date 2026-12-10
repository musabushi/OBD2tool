using System.Text;
using AudiAI.Core.Bridge;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.Bridge;

/// <summary>
/// In-memory J2534 stand-in with a minimal simulated ECU. It follows the documented state
/// machine and error codes so the protocol, the bridge and the application can be exercised
/// end to end without a vehicle, a driver or a cable. It never touches hardware and never
/// claims to.
/// </summary>
public sealed class SimulatedPassThru : IPassThruApi
{
    private static readonly HashSet<string> SupportedProtocols =
        new(StringComparer.OrdinalIgnoreCase) { "iso15765", "iso9141" };

    private static readonly HashSet<int> SupportedBaudRates = [250_000, 500_000];

    private readonly bool _attached;
    private readonly HashSet<int> _devices = [];
    private readonly Dictionary<int, int> _channels = [];
    private readonly Dictionary<int, byte[]> _pendingRequests = [];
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
        _pendingRequests.Remove(deviceId);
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

    public int WriteMsgs(int channelId, byte[] data)
    {
        if (!_channels.ContainsKey(channelId))
        {
            throw new PassThruException(J2534Status.InvalidChannelId, $"Channel {channelId} is not open.");
        }

        if (data is null || data.Length == 0)
        {
            throw new PassThruException(J2534Status.NullParameter, "Request data must not be empty.");
        }

        _pendingRequests[channelId] = data;
        return data.Length;
    }

    public int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout)
    {
        numMsgs = 0;

        if (!_channels.ContainsKey(channelId))
        {
            throw new PassThruException(J2534Status.InvalidChannelId, $"Channel {channelId} is not open.");
        }

        if (!_pendingRequests.TryGetValue(channelId, out var request) || request is null)
        {
            // No pending request: nothing to respond to yet.
            return J2534Status.NoError;
        }

        var response = SimulateEcuResponse(request);
        var copyLength = Math.Min(response.Length, buffer.Length);
        Array.Copy(response, 0, buffer, 0, copyLength);
        numMsgs = 1;
        _pendingRequests.Remove(channelId);
        return copyLength;
    }

    /// <summary>Simulated adapter voltage: a healthy 12 V battery while attached.</summary>
    public int ReadBatteryMillivolts(int deviceId)
    {
        if (!_devices.Contains(deviceId))
        {
            throw new PassThruException(J2534Status.InvalidDeviceId, $"Device {deviceId} is not open.");
        }

        if (!_attached)
        {
            throw new PassThruException(J2534Status.DeviceNotConnected, "No simulated adapter is attached.");
        }

        return 12_640;
    }

    private static byte[] SimulateEcuResponse(byte[] request)
    {
        // Minimal simulated ECU: responds to OBD-II requests with a positive response.
        // Response format: [mode | 0x40, PID, data...]
        if (request.Length < 2)
        {
            return [0x7F, request[0], (byte)J2534Status.InvalidIoctlValue];
        }

        var mode = request[0];
        var pid = request[1];

        return mode switch
        {
            ObdIIMode.ShowCurrentData => SimulateMode01Response(pid),
            ObdIIMode.ShowFreezeFrameData => SimulateFreezeFrameResponse(pid),
            ObdIIMode.ShowConfirmedDTCs => SimulateConfirmedDtcResponse(),
            ObdIIMode.ShowPendingDTCs => SimulatePendingDtcResponse(),
            ObdIIMode.RequestVehicleInformation => SimulateVehicleInfoResponse(pid),
            _ => [0x7F, mode, (byte)J2534Status.NotSupported],
        };
    }

    private static byte[] SimulateMode01Response(byte pid)
    {
        // Positive response: [0x41, PID, data...]
        return pid switch
        {
            0x00 => [0x41, 0x00, 0xFF, 0xFF, 0xFF, 0xFF], // PIDs 01-20 supported
            0x05 => [0x41, 0x05, 0x5A], // 90°C coolant
            0x06 => [0x41, 0x06, 0x80], // 0% short-term trim
            0x0C => [0x41, 0x0C, 0x0B, 0x2B], // 725 rpm
            0x0D => [0x41, 0x0D, 0x00], // 0 km/h
            0x0F => [0x41, 0x0F, 0x5A], // 90°C intake air
            0x10 => [0x41, 0x10, 0x00, 0x00], // 0 g/s MAF
            0x11 => [0x41, 0x11, 0x80], // 50% throttle
            0x14 => [0x41, 0x14, 0x64], // 0.5V O2 sensor
            0x42 => [0x41, 0x42, 0x8C, 0xA0], // 14.2V control module
            0x44 => [0x41, 0x44, 0x03, 0xE8], // lambda 1.0
            _ => [0x41, pid], // Supported but no data
        };
    }

    private static byte[] SimulateFreezeFrameResponse(byte pid)
    {
        // Freeze frame: [0x42, PID, frame#=0x00, data...]
        return [0x42, pid, 0x00];
    }

    private static byte[] SimulateConfirmedDtcResponse()
    {
        // [0x43, PID_echo=0x00, DTC_high=0x03, DTC_low=0x00, status=0x18]
        // P0300: type P, digits 0300
        return [0x43, 0x00, 0x03, 0x00, 0x18];
    }

    private static byte[] SimulatePendingDtcResponse()
    {
        // [0x47, DTC_high, DTC_low, status]
        return [0x47, 0x00, 0x30, 0x18];
    }

    private static byte[] SimulateVehicleInfoResponse(byte pid)
    {
        return pid switch
        {
            0x00 => [0x49, 0x00, 0x01, 0x02, 0x03], // PIDs 01-20 supported for mode 09
            0x02 => [0x49, 0x02, ..EncodeString("VIN123456789")], // VIN
            _ => [0x49, pid],
        };
    }

    private static byte[] EncodeString(string s) => Encoding.ASCII.GetBytes(s);
}
