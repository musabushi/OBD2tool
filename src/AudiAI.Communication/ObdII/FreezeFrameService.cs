using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using Microsoft.Extensions.Logging;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Reads Mode 02 (Freeze Frame) PID data for a specific DTC index.
/// </summary>
public sealed class FreezeFrameService
{
    private const byte ModeFreezeFrame = 0x02;
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);
    private const int DefaultCanId = 0x7E0; // Engine ECU physical request ID

    private readonly IOBDIIClient _client;
    private readonly ILogger<FreezeFrameService> _logger;

    // Standard freeze frame PIDs per SAE J1979 / ISO 15031-5
    private static readonly byte[] StandardFreezeFramePids =
    [
        0x0C, // Engine RPM
        0x05, // Engine Coolant Temperature
        0x0F, // Intake Air Temperature
        0x0B, // Intake Manifold Absolute Pressure (MAP)
        0x0D, // Vehicle Speed
        0x04, // Calculated Load Value
        0x11, // Throttle Position
        0x10, // MAF Air Flow Rate
        0x14, // O2 Sensor 1 (Bank 1) - Voltage
        0x15, // O2 Sensor 2 (Bank 1) - Voltage
        0x42, // Control Module Voltage
    ];

    public FreezeFrameService(IOBDIIClient client, ILogger<FreezeFrameService> logger)
    {
        _client = ObdRequestBoundary.Ensure(client ?? throw new ArgumentNullException(nameof(client)));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Reads freeze frame data for a specific DTC index (0-based from Mode 03/07 list).
    /// </summary>
    /// <param name="dtcIndex">0-based index of the DTC in the Mode 03/07 list.</param>
    /// <param name="canId">Physical CAN request ID (e.g., 0x7E0 for engine ECU).</param>
    /// <param name="timeout">Request timeout.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Freeze frame data with decoded PID values, or error status.</returns>
    public async Task<ReadResult<FreezeFrameData>> ReadFreezeFrameAsync(
        int dtcIndex,
        int canId = DefaultCanId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (dtcIndex < 0)
        {
            return ReadResult<FreezeFrameData>.Error("DTC-index måste vara >= 0.");
        }

        var request = new ObdIIRequest(ModeFreezeFrame, 0x02, new[] { (byte)dtcIndex });
        var timeoutValue = timeout ?? TimeSpan.FromSeconds(5);

        var result = await _client.SendRequestAsync(request, timeoutValue, cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            _logger.LogWarning("Freeze Frame PID 0x02 misslyckades: {Message}", result.Message);
            return ReadResult<FreezeFrameData>.Error(result.Message);
        }

        var response = result.Response;
        if (response is null)
        {
            _logger.LogWarning("Freeze Frame svarade utan data");
            return ReadResult<FreezeFrameData>.Error("Tomt svar från ECU");
        }

        if (!response.EchoesMode(ModeFreezeFrame) || response.Pid != request.Pid)
        {
            _logger.LogWarning("Freeze Frame svarade med felaktigt mode/PID: 0x{Mode:X2}/0x{Pid:X2}",
                response.Mode, response.Pid);
            return ReadResult<FreezeFrameData>.Error(
                $"Felaktigt svar (mode 0x{response.Mode:X2}, PID 0x{response.Pid:X2})");
        }

        try
        {
            var freezeFrame = ParseFreezeFrameResponse(response.Data.ToArray(), dtcIndex);
            _logger.LogDebug("Freeze Frame läst för DTC-index {Index}: {Count} PIDs", dtcIndex, freezeFrame.PidValues.Count);
            return ReadResult<FreezeFrameData>.Live(freezeFrame);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fel vid tolkning av Freeze Frame svar");
            return ReadResult<FreezeFrameData>.Error($"Fel vid tolkning: {ex.Message}");
        }
    }

    private FreezeFrameData ParseFreezeFrameResponse(IReadOnlyList<byte> data, int dtcIndex)
    {
        // Mode 02 response format: 42 02 [dtcIndex] [pid1] [data1...] [pid2] [data2...] ...
        if (data.Count < 1)
        {
            throw new ArgumentException("Freeze Frame data too short");
        }

        var returnedDtcIndex = data[0];
        var pidData = data.Skip(1).ToArray();

        var pidValues = new List<FreezeFramePid>();

        // Parse PID data: each PID is 1 byte followed by N data bytes
        // We need to know the expected data length for each PID
        var offset = 0;
        while (offset < pidData.Length)
        {
            var pid = pidData[offset];
            offset++;

            // Find the sensor definition for this PID
            var sensor = ObdSensorCatalogue.Create().FirstOrDefault(s => s.ObdPid == pid);
            if (sensor == null || sensor.ObdPid is null)
            {
                // Unknown PID - skip remaining data for this PID (assume 1 byte for safety)
                offset++;
                continue;
            }

            // Determine expected data length for this PID
            int dataLength = GetExpectedDataLength(sensor);
            if (offset + dataLength > pidData.Length)
            {
                break; // Incomplete data
            }

            var dataBytes = pidData.Skip(offset).Take(dataLength).ToArray();
            offset += dataLength;

            try
            {
                var value = ObdIIProtocol.DecodeSensorValue(sensor, dataBytes);
                var unit = sensor.Unit ?? "";
                var name = sensor.DisplayName;
                var source = $"PID 0x{pid:X2}";

                pidValues.Add(new FreezeFramePid(
                    Pid: (byte)sensor.ObdPid.Value,
                    Name: name,
                    Value: value,
                    Unit: unit,
                    Source: source));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Fel vid avkodning av PID 0x{Pid:X2} i Freeze Frame", pid);
            }
        }

        // Get DTC code from catalogue if available (index-based)
        var dtcCode = GetDtcCodeByIndex(offset);
        
        return new FreezeFrameData(dtcCode, pidValues);
    }

    private static int GetExpectedDataLength(SensorDefinition sensor)
    {
        return sensor.Decode switch
        {
            ObdPidDecode.O2SensorVoltage => 2,
            ObdPidDecode.LookupByte => 1,
            ObdPidDecode.FuelPressureRel => 1,
            _ => sensor.ObdPid switch
            {
                0x0C => 2, // RPM: 2 bytes
                0x0D => 1, // Speed: 1 byte
                0x10 => 2, // MAF: 2 bytes
                0x11 => 1, // Throttle: 1 byte
                0x14 => 2, // O2 voltage: 2 bytes
                0x15 => 2, // O2 voltage: 2 bytes
                0x42 => 2, // Voltage: 2 bytes
                0x05 => 1, // Coolant temp: 1 byte
                0x0F => 1, // IAT: 1 byte
                0x0B => 1, // MAP: 1 byte
                _ => 2 // Default to 2 bytes for linear PIDs
            }
        };
    }

    private string GetDtcCodeByIndex(int index)
    {
        // In a real implementation, this would map to the actual DTC from Mode 03/07 list
        // For now, return a placeholder
        return $"DTC_Index_{index}";
    }
}