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

    private static readonly byte[] BitmapBlockPids = [0x00, 0x20, 0x40, 0x60, 0x80, 0xA0, 0xC0, 0xE0];

    private readonly IOBDIIClient _client;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public LiveDataService(IOBDIIClient client) =>
        _client = ObdRequestBoundary.Ensure(client ?? throw new ArgumentNullException(nameof(client)));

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
    /// Reads Mode 01 PID 0x00 first and follows only advertised bitmap links. An advertised block
    /// that fails or answers malformed data is an error, not a silently truncated support list.
    /// The request boundary caches the verified blocks for the current session and responder.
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
                    return result.Failure == DiagnosticReadFailure.Unsupported
                        ? ReadResult<IReadOnlyList<byte>>.Unsupported(result.Message)
                        : ClassifyFailure<IReadOnlyList<byte>>(firstBlock: block == 0, result.Message);
                }

                var data = result.Response.Data;
                for (var i = 0; i < ObdPidSupport.BitmapLength; i++)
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

                if (block == BitmapBlockPids.Length - 1)
                {
                    break;
                }

                var nextBlock = BitmapBlockPids[block + 1];
                if (!ObdPidSupport.Supports(data, nextBlock))
                {
                    break;
                }
            }

            return ReadResult<IReadOnlyList<byte>>.Live(pids);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Reads the VIN (Mode 09, PID 0x02). Eligibility is protocol-specific: Mode 09 PID 0x00 is
    /// read first, and the VIN request is only sent when that bitmap advertises PID 0x02. Real
    /// ECUs then answer "49 02 01 &lt;17 ASCII bytes&gt;", so a leading count byte is skipped.
    /// </summary>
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

            // ISO 15031-5: Mode 09 PID 0x00 advertises which vehicle-information PIDs are supported.
            // Checking it keeps a VIN request off ECUs that do not advertise PID 0x02.
            ObdIIResult support;
            try
            {
                support = await _client.SendRequestAsync(
                    new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x00),
                    timeout ?? DefaultTimeout,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return ReadResult<string>.Error($"Kommunikationsfel: {ex.Message}");
            }

            if (!support.Success || support.Response is null)
            {
                return ClassifyFailure<string>(firstBlock: true, support.Message);
            }

            if (!support.Response.EchoesMode(ObdIIMode.RequestVehicleInformation) || support.Response.Pid != 0x00)
            {
                return ReadResult<string>.Error("Mode 09 PID 00-svaret matchar inte förfrågan.");
            }

            if (support.Response.Data.Count < ObdPidSupport.BitmapLength)
            {
                return ReadResult<string>.Error(
                    $"Mode 09 PID 00-svaret är för kort ({support.Response.Data.Count} byte, väntade 4).");
            }

            if (!ObdPidSupport.Supports(support.Response.Data, 0x02))
            {
                return ReadResult<string>.Unsupported(
                    "ECU:n annonserar inte VIN (Mode 09 PID 0x02) i sin PID 00-bitmapp.");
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

            if (!result.Response.EchoesMode(ObdIIMode.RequestVehicleInformation) || result.Response.Pid != 0x02)
            {
                return ReadResult<string>.Error("VIN-svaret matchar inte Mode 09 PID 0x02-förfrågan.");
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

            if (!result.Response.EchoesMode(ObdIIMode.ShowFreezeFrameData) || result.Response.Pid != pid)
            {
                return ReadResult<IReadOnlyList<byte>>.Error("Freeze-frame-svaret matchar inte förfrågad PID.");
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

            // ISO 15031-5: Mode 01 PID 0x01 is mandatory and carries the MIL state and the number of
            // confirmed DTCs. Requiring it keeps Mode 03 on an ECU that is actually OBD-qualified and
            // gives a count to cross-check the Mode 03 answer against.
            int? monitorDtcCount = null;
            if (mode == ObdIIMode.ShowConfirmedDTCs)
            {
                ObdIIResult monitor;
                try
                {
                    monitor = await _client.SendRequestAsync(
                        new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x01),
                        timeout ?? DefaultTimeout,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    return ReadResult<IReadOnlyList<DtcRecord>>.Error($"Kommunikationsfel: {ex.Message}");
                }

                if (!monitor.Success || monitor.Response is null)
                {
                    return monitor.Failure == DiagnosticReadFailure.Unsupported
                        ? ReadResult<IReadOnlyList<DtcRecord>>.Unsupported(
                            "ECU:n svarar inte på Mode 01 PID 0x01 (OBD-kvalificering saknas).")
                        : ClassifyFailure<IReadOnlyList<DtcRecord>>(firstBlock: true, monitor.Message);
                }

                if (monitor.Response.Data.Count < 1)
                {
                    return ReadResult<IReadOnlyList<DtcRecord>>.Error("Mode 01 PID 0x01-svaret saknar data.");
                }

                monitorDtcCount = monitor.Response.Data[0] & 0x7F;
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

            var status = mode == ObdIIMode.ShowConfirmedDTCs ? DtcStatus.Stored : DtcStatus.Pending;
            if (result.Response.DtcCount is { } count)
            {
                if (result.Response.Data.Count != count * 2)
                {
                    return ReadResult<IReadOnlyList<DtcRecord>>.Error("DTC-antalet matchar inte OBD-svarets längd.");
                }

                if (monitorDtcCount is { } advertised && advertised != count)
                {
                    return ReadResult<IReadOnlyList<DtcRecord>>.Error(
                        $"Mode 03 anger {count} felkoder men Mode 01 PID 0x01 anger {advertised}.");
                }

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

            // Transport that does not validate the count byte (for example the VAS USB path):
            // parse ISO 15031-5 framing here instead of assuming three-byte UDS records.
            if (!TryParseDtcs(result.Response.Data, status, monitorDtcCount, out var parsed))
            {
                return ReadResult<IReadOnlyList<DtcRecord>>.Error(
                    "DTC-svarets längd matchar varken ISO 15031-5-räkning eller hela tvåbytekoder.");
            }

            return ReadResult<IReadOnlyList<DtcRecord>>.Live(parsed);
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

    /// <summary>
    /// Parses a Mode 03/07 payload that arrived without a validated <c>DtcCount</c>.
    /// ISO 15031-5 frames CAN answers as "&lt;count&gt; &lt;two-byte DTC&gt;..." and a payload of
    /// whole two-byte codes is also accepted. Three-byte UDS records are never assumed here:
    /// that would turn a valid Mode 03 answer into a wrong fault code.
    /// </summary>
    private static bool TryParseDtcs(
        IReadOnlyList<byte> data,
        DtcStatus status,
        int? monitorDtcCount,
        out IReadOnlyList<DtcRecord> dtcs)
    {
        dtcs = Array.Empty<DtcRecord>();

        int count;
        int offset;
        if (data.Count == 0)
        {
            // Valid empty result: the ECU answered with no stored codes.
            return true;
        }

        if (data[0] <= 0x7F && data.Count == 1 + (data[0] * 2))
        {
            count = data[0];
            offset = 1;
        }
        else if (data.Count % 2 == 0)
        {
            count = data.Count / 2;
            offset = 0;
        }
        else
        {
            return false;
        }

        if (monitorDtcCount is { } advertised && advertised != count)
        {
            return false;
        }

        var timestamp = DateTimeOffset.UtcNow;
        var records = new DtcRecord[count];
        for (var index = 0; index < count; index++)
        {
            records[index] = new DtcRecord
            {
                Code = ObdIIProtocol.DecodeDtc(data[offset + (index * 2)], data[offset + (index * 2) + 1]),
                Status = status,
                DetectedUtc = timestamp,
            };
        }

        dtcs = records;
        return true;
    }
}
