using System.Text;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Read-only OBD-II live-data service over the existing <see cref="IOBDIIClient"/> transport
/// (J2534 bridge or VAS TCP). It never opens a connection itself: when the client is not
/// attached it only attaches to an already-open session, and if none exists every result is
/// <see cref="ReadingStatus.Disconnected"/> without any vehicle traffic.
///
/// All reads are serialized through one gate, so live polling never issues parallel requests
/// that could disturb other diagnostics on the same channel. No value is ever fabricated:
/// a value is only present on <see cref="ReadingStatus.Live"/> results.
/// </summary>
public sealed class LiveDataService
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(2);

    private static readonly byte[] BitmapBlockPids = [0x00, 0x20, 0x40, 0x60];

    private readonly IOBDIIClient _client;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public LiveDataService(IOBDIIClient client) =>
        _client = client ?? throw new ArgumentNullException(nameof(client));

    /// <summary>True when the underlying client is attached to an open session.</summary>
    public bool IsOpen => _client.IsOpen;

    /// <summary>Attaches to an already-open session only; never opens a connection to the vehicle.</summary>
    public Task AttachAsync(CancellationToken cancellationToken = default) =>
        _client.IsOpen ? Task.CompletedTask : _client.OpenAsync(cancellationToken);

    /// <summary>
    /// Reads every sensor sequentially (Mode 01) and returns one reading per sensor.
    /// Without an open session all readings are Disconnected and nothing is sent.
    /// </summary>
    public async Task<IReadOnlyList<LiveSensorReading>> ReadSensorsAsync(
        IReadOnlyList<SensorDefinition> sensors,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sensors);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await EnsureAttachedAsync(cancellationToken).ConfigureAwait(false))
            {
                return sensors
                    .Select(s => LiveSensorReading.FromSensor(
                        s, ReadingStatus.Disconnected, null, "Ingen öppen session."))
                    .ToList();
            }

            var readings = new List<LiveSensorReading>(sensors.Count);
            foreach (var sensor in sensors)
            {
                readings.Add(await ReadOneSensorAsync(sensor, timeout, cancellationToken)
                    .ConfigureAwait(false));
            }

            return readings;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Reads the supported-PID bitmap blocks (0x00/0x20/0x40/0x60). Later blocks that answer
    /// negatively just end the scan; if the very first block fails the result is classified
    /// (Unsupported on a negative answer, otherwise Error).
    /// </summary>
    public async Task<ReadResult<IReadOnlyList<byte>>> ReadSupportedPidsAsync(
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await EnsureAttachedAsync(cancellationToken).ConfigureAwait(false))
            {
                return ReadResult<IReadOnlyList<byte>>.Disconnected();
            }

            var pids = new List<byte>();
            for (var block = 0; block < BitmapBlockPids.Length; block++)
            {
                var blockPid = BitmapBlockPids[block];
                ObdIIResult result;
                try
                {
                    result = await _client.SendRequestAsync(
                        new ObdIIRequest(ObdIIMode.ShowCurrentData, blockPid),
                        timeout ?? DefaultTimeout,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    return ClassifyFailure<IReadOnlyList<byte>>(block == 0, $"Kommunikationsfel: {ex.Message}");
                }

                if (!result.Success || result.Response is null)
                {
                    if (block > 0)
                    {
                        break; // ECU has no further bitmap block: normal end of scan
                    }

                    return ClassifyFailure<IReadOnlyList<byte>>(firstBlock: true, result.Message);
                }

                var data = result.Response.Data;
                if (data.Count < 4)
                {
                    if (block > 0)
                    {
                        break;
                    }

                    return ReadResult<IReadOnlyList<byte>>.Error("Stödda-PID-svaret är för kort.");
                }

                for (var i = 0; i < 4; i++)
                {
                    for (var bit = 0; bit < 8; bit++)
                    {
                        if ((data[i] & (0x80 >> bit)) == 0)
                        {
                            continue;
                        }

                        var pid = blockPid + (i * 8) + bit + 1;
                        if (pid is > 0 and <= 0xFF)
                        {
                            pids.Add((byte)pid);
                        }
                    }
                }
            }

            return ReadResult<IReadOnlyList<byte>>.Live(pids);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Reads the VIN (Mode 09, PID 0x02). Handles the leading count byte real ECUs send.</summary>
    public async Task<ReadResult<string>> ReadVinAsync(
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await EnsureAttachedAsync(cancellationToken).ConfigureAwait(false))
            {
                return ReadResult<string>.Disconnected();
            }

            ObdIIResult result;
            try
            {
                result = await _client.SendRequestAsync(
                    new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02),
                    timeout ?? DefaultTimeout,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return ReadResult<string>.Error($"Kommunikationsfel: {ex.Message}");
            }

            if (!result.Success || result.Response is null)
            {
                return ClassifyFailure<string>(firstBlock: true, result.Message);
            }

            var data = result.Response.Data.ToArray();
            // Real ECUs answer "49 02 01 <17 ASCII bytes>": the 0x01 is a count/info byte.
            if (data.Length == 18 && data[0] <= 0x0F)
            {
                data = data[1..];
            }

            var vin = Encoding.ASCII.GetString(data).Trim('\0', ' ', '\r', '\n');
            return vin.Length == 0
                ? ReadResult<string>.Error("VIN-svaret var tomt.")
                : ReadResult<string>.Live(vin);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Reads confirmed DTCs (Mode 03).</summary>
    public Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadConfirmedDtcsAsync(
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        ReadDtcsAsync(ObdIIMode.ShowConfirmedDTCs, timeout, cancellationToken);

    /// <summary>Reads pending DTCs (Mode 07).</summary>
    public Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadPendingDtcsAsync(
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        ReadDtcsAsync(ObdIIMode.ShowPendingDTCs, timeout, cancellationToken);

    /// <summary>Reads freeze-frame data for one PID (Mode 02). Read-only.</summary>
    public async Task<ReadResult<IReadOnlyList<byte>>> ReadFreezeFrameAsync(
        byte pid,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await EnsureAttachedAsync(cancellationToken).ConfigureAwait(false))
            {
                return ReadResult<IReadOnlyList<byte>>.Disconnected();
            }

            ObdIIResult result;
            try
            {
                result = await _client.SendRequestAsync(
                    new ObdIIRequest(ObdIIMode.ShowFreezeFrameData, pid),
                    timeout ?? DefaultTimeout,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return ReadResult<IReadOnlyList<byte>>.Error($"Kommunikationsfel: {ex.Message}");
            }

            if (!result.Success || result.Response is null)
            {
                return ClassifyFailure<IReadOnlyList<byte>>(firstBlock: true, result.Message);
            }

            return ReadResult<IReadOnlyList<byte>>.Live(result.Response.Data.ToList());
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadDtcsAsync(
        byte mode,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await EnsureAttachedAsync(cancellationToken).ConfigureAwait(false))
            {
                return ReadResult<IReadOnlyList<DtcRecord>>.Disconnected();
            }

            ObdIIResult result;
            try
            {
                result = await _client.SendRequestAsync(
                    new ObdIIRequest(mode, 0x00),
                    timeout ?? DefaultTimeout,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return ReadResult<IReadOnlyList<DtcRecord>>.Error($"Kommunikationsfel: {ex.Message}");
            }

            if (!result.Success || result.Response is null)
            {
                return result.Failure switch
                {
                    DiagnosticReadFailure.Unsupported => ReadResult<IReadOnlyList<DtcRecord>>.Unsupported(result.Message),
                    DiagnosticReadFailure.NoResponse => ReadResult<IReadOnlyList<DtcRecord>>.NoResponse(result.Message),
                    _ => ClassifyFailure<IReadOnlyList<DtcRecord>>(firstBlock: true, result.Message),
                };
            }

            if (result.Response.Mode != (mode | 0x40))
            {
                return ReadResult<IReadOnlyList<DtcRecord>>.Error("OBD-svaret gäller en annan felkodstjänst.");
            }
            if (result.Response.DtcCount is { } count)
            {
                if (result.Response.Data.Count != count * 2)
                {
                    return ReadResult<IReadOnlyList<DtcRecord>>.Error("DTC-antalet matchar inte OBD-svarets längd.");
                }

                var status = mode == ObdIIMode.ShowConfirmedDTCs ? DtcStatus.Stored : DtcStatus.Pending;
                var timestamp = DateTimeOffset.UtcNow;
                var dtcs = new DtcRecord[count];
                for (var index = 0; index < count; index++)
                {
                    dtcs[index] = new DtcRecord
                    {
                        Code = ObdIIProtocol.DecodeDtc(result.Response.Data[index * 2], result.Response.Data[index * 2 + 1]),
                        Status = status,
                        DetectedUtc = timestamp,
                    };
                }
                return ReadResult<IReadOnlyList<DtcRecord>>.Live(dtcs) with { CorrelatedResponse = true };
            }

            return ReadResult<IReadOnlyList<DtcRecord>>.Live(ParseDtcs(result.Response.Data));
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<LiveSensorReading> ReadOneSensorAsync(
        SensorDefinition sensor,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        if (sensor.ObdPid is null)
        {
            return LiveSensorReading.FromSensor(
                sensor, ReadingStatus.Unsupported, null, "Inget Mode 01-PID (kräver annan mode).");
        }

        var pid = (byte)sensor.ObdPid.Value;

        ObdIIResult result;
        try
        {
            result = await _client.SendRequestAsync(
                new ObdIIRequest(ObdIIMode.ShowCurrentData, pid),
                timeout ?? DefaultTimeout,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return LiveSensorReading.FromSensor(
                sensor, ReadingStatus.Error, null, $"Kommunikationsfel: {ex.Message}");
        }

        if (!result.Success || result.Response is null)
        {
            return LiveSensorReading.FromSensor(
                sensor,
                IsNegativeResponse(result.Message) ? ReadingStatus.Unsupported : ReadingStatus.Error,
                null,
                result.Message);
        }

        var response = result.Response;
        if (!response.EchoesMode(ObdIIMode.ShowCurrentData) || response.Pid != pid)
        {
            return LiveSensorReading.FromSensor(
                sensor,
                ReadingStatus.Error,
                null,
                $"Oväntat svar: mode 0x{response.Mode:X2}, PID 0x{response.Pid:X2}.");
        }

        try
        {
            var value = ObdIIProtocol.DecodeSensorValue(sensor, response.Data.ToArray());
            return LiveSensorReading.FromSensor(sensor, ReadingStatus.Live, value, string.Empty);
        }
        catch (ObdIIProtocolException ex)
        {
            return LiveSensorReading.FromSensor(sensor, ReadingStatus.Error, null, ex.Message);
        }
    }

    private async Task<bool> EnsureAttachedAsync(CancellationToken cancellationToken)
    {
        if (_client.IsOpen)
        {
            return true;
        }

        // Attach to an already-open session only; never open a connection to the vehicle.
        await _client.OpenAsync(cancellationToken).ConfigureAwait(false);
        return _client.IsOpen;
    }

    private static ReadResult<T> ClassifyFailure<T>(bool firstBlock, string message) where T : class =>
        IsNegativeResponse(message)
            ? ReadResult<T>.Unsupported(message)
            : ReadResult<T>.Error(message);

    private static bool IsNegativeResponse(string message) =>
        message.Contains("negative response", StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<DtcRecord> ParseDtcs(IReadOnlyList<byte> data)
    {
        var dtcs = new List<DtcRecord>();
        // Each DTC is 3 bytes: high, low, status.
        for (var i = 0; i + 2 < data.Count; i += 3)
        {
            var code = ObdIIProtocol.DecodeDtc(data[i], data[i + 1]);
            var status = data[i + 2] switch
            {
                0x18 => DtcStatus.Stored,
                0x10 => DtcStatus.Pending,
                _ => DtcStatus.Unknown
            };
            dtcs.Add(new DtcRecord
            {
                Code = code,
                Status = status,
                DetectedUtc = DateTimeOffset.UtcNow
            });
        }

        return dtcs;
    }
}
