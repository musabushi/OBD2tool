using System.Text;
using AudiAI.Communication.J2534;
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

    /// <summary>Simulated ECUs: engine (0x7E0) and gearbox (0x7E1). Nothing else answers.</summary>
    private static readonly HashSet<int> SimulatedEcuCanIds = [0x7E0, 0x7E1];

    private const string SimulatedUdsVin = "WAUZZZ8P37A123456";

    private readonly bool _attached;
    private readonly HashSet<int> _devices = [];
    private readonly Dictionary<int, int> _channels = [];
    private readonly Dictionary<int, (int CanId, byte[] Request)> _pendingRequests = [];
    private int _nextDeviceId;
    private int _nextChannelId;
    private int _writeCount;

    public int WriteCount => _writeCount;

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

    public int WriteMsgs(int channelId, byte[] data) => WriteMsgs(channelId, data, 0x7E0);

    public int WriteMsgs(int channelId, byte[] data, int canId)
    {
        if (!_channels.ContainsKey(channelId))
        {
            throw new PassThruException(J2534Status.InvalidChannelId, $"Channel {channelId} is not open.");
        }

        if (data is null || data.Length == 0)
        {
            throw new PassThruException(J2534Status.NullParameter, "Request data must not be empty.");
        }

        _pendingRequests[channelId] = (canId, data);
        _writeCount++;
        return data.Length;
    }

    public int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout) =>
        ReadMsgs(channelId, buffer, out numMsgs, timeout, expectedResponseCanId: 0);

    public int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout, int expectedResponseCanId)
    {
        numMsgs = 0;

        if (!_channels.ContainsKey(channelId))
        {
            throw new PassThruException(J2534Status.InvalidChannelId, $"Channel {channelId} is not open.");
        }

        if (!_pendingRequests.TryGetValue(channelId, out var pending))
        {
            // No pending request: nothing to respond to yet.
            return J2534Status.NoError;
        }

        // Only the simulated ECUs answer at all; a request to another address stays pending
        // so the caller sees a timeout, exactly like a module that is not on the bus.
        if (!SimulatedEcuCanIds.Contains(pending.CanId))
        {
            return J2534Status.NoError;
        }

        // The simulated ECU only answers on its own response id (request + 8). A request
        // addressed to another ECU stays pending, so the caller sees a timeout — exactly
        // like a physical request with no answering module.
        var responseCanId = pending.CanId + 8;
        var matches = expectedResponseCanId == 0
            ? IsoTpFraming.IsObdResponseId(responseCanId)
            : IsoTpFraming.IsResponseId(responseCanId, expectedResponseCanId);
        if (!matches)
        {
            return J2534Status.NoError;
        }

        var response = SimulateEcuResponse(pending.Request);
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

            // Read-only UDS services used by the Diagnostics page.
            0x22 when request.Length >= 3 =>
                SimulateUdsReadDataByIdentifier((ushort)((request[1] << 8) | request[2])),
            0x19 when request.Length >= 3 && request[1] == 0x02 => SimulateUdsDtcByStatusMask(request[2]),

            // UDS write/control/session services are refused by the simulated ECU: a real
            // ECU would answer serviceNotSupported (0x11) for services it does not expose,
            // and this tool never sends them anyway.
            >= 0x10 and <= 0x3E => [0x7F, mode, 0x11],

            _ => [0x7F, mode, (byte)J2534Status.NotSupported],
        };
    }

    private static byte[] SimulateUdsReadDataByIdentifier(ushort did) => did switch
    {
        0xF190 => [0x62, 0xF1, 0x90, .. EncodeString(SimulatedUdsVin)],
        _ => [0x7F, 0x22, 0x31], // requestOutOfRange
    };

    private static byte[] SimulateUdsDtcByStatusMask(byte mask) =>
        // 59 02 <statusAvailabilityMask> <three DTC bytes> <status>.
        [0x59, 0x02, mask, 0x03, 0x00, 0x00, 0x18];

    private static byte[] SimulateMode01Response(byte pid)
    {
        // Positive response: [0x41, PID, data...]. Covers the whole ObdSensorCatalogue so
        // live-data polling works against the simulator; 0x60 answers negatively to mark
        // the end of the supported-PID bitmap blocks.
        return pid switch
        {
            0x00 => [0x41, 0x00, 0xFF, 0xFF, 0xFF, 0xFF], // PIDs 01-20 supported
            0x03 => [0x41, 0x03, 0x02], // fuel system: closed loop
            0x04 => [0x41, 0x04, 0x40], // ~25% calculated load
            0x05 => [0x41, 0x05, 0x5A], // 50°C coolant (raw 90 - 40)
            0x06 => [0x41, 0x06, 0x80], // 0% short-term trim
            0x08 => [0x41, 0x08, 0x80], // 0% long-term trim
            0x0B => [0x41, 0x0B, 0x24], // 36 kPa MAP
            0x0C => [0x41, 0x0C, 0x0B, 0x2B], // 714.75 rpm
            0x0D => [0x41, 0x0D, 0x00], // 0 km/h
            0x0E => [0x41, 0x0E, 0x80], // 0° timing advance
            0x0F => [0x41, 0x0F, 0x5A], // 50°C intake air
            0x10 => [0x41, 0x10, 0x00, 0x00], // 0 g/s MAF
            0x11 => [0x41, 0x11, 0x80], // ~50% throttle
            0x14 => [0x41, 0x14, 0x80, 0x64], // O2: ER 1.0, 0.5 V
            0x15 => [0x41, 0x15, 0x80, 0x5A], // O2: ER 1.0, 0.45 V
            0x1C => [0x41, 0x1C, 0x02], // OBD requirements: EOBD
            0x20 => [0x41, 0x20, 0x94, 0x82, 0x80, 0x00], // bitmap: 0x21,0x24,0x26,0x29,0x2F,0x31
            0x21 => [0x41, 0x21, 0x00, 0x64], // 100 km with MIL
            0x24 => [0x41, 0x24, 0x80, 0x00], // commanded lambda 1.0
            0x26 => [0x41, 0x26, 0x1E], // 90 kPa relative fuel pressure
            0x29 => [0x41, 0x29, 0x80], // 0% EGR error
            0x2F => [0x41, 0x2F, 0x80], // ~50% fuel level
            0x31 => [0x41, 0x31, 0x03, 0xE8], // 1000 km since codes cleared
            0x40 => [0x41, 0x40, 0x54, 0x00, 0x80, 0x10], // bitmap: 0x42,0x44,0x46,0x51,0x5C
            0x42 => [0x41, 0x42, 0x8C, 0xA0], // 14.2V control module
            0x44 => [0x41, 0x44, 0x80, 0x00], // lambda 1.0
            0x46 => [0x41, 0x46, 0x46], // 30°C ambient air
            0x51 => [0x41, 0x51, 0x01], // fuel type: petrol
            0x5C => [0x41, 0x5C, 0x6E], // 70°C oil temperature
            0x60 => [0x7F, 0x01, 0x31], // negative: no further bitmap blocks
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
