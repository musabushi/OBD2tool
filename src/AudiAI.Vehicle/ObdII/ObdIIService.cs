using System.Text;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Vehicle.ObdII;

/// <summary>
/// Hög nivå-tjänst för OBD-II-läsning (Mode 01, 02, 03, 07, 09).
/// Endast läsning — inga felkoder rensas, ingen ECU-programmering, ingen komponentaktivering.
/// Transportoberoende: använder <see cref="IOBDIIClient"/> som kan implementeras över
/// J2534-brygga eller VAS TCP.
/// </summary>
public sealed class ObdIIService
{
    private readonly IOBDIIClient _client;

    public ObdIIService(IOBDIIClient client) => _client = client ?? throw new ArgumentNullException(nameof(client));

    public bool IsOpen => _client.IsOpen;

    /// <summary>Läser stödda PIDs (0x00) och returnerar en bitmappa över stödda PIDs 01–20.</summary>
    public async Task<IReadOnlyList<byte>> ReadSupportedPidsAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);

        var result = await _client.SendRequestAsync(
            new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00),
            timeout: TimeSpan.FromSeconds(2),
            cancellationToken).ConfigureAwait(false);

        if (!result.Success || result.Response is null)
        {
            throw new ObdIIServiceException($"Kunde inte läsa stödda PIDs: {result.Message}");
        }

        var pids = new List<byte>();
        var data = result.Response.Data;
        // Varje bit motsvarar en PID 01–20. Byte 0 = PIDs 01–08, byte 1 = 09–16, byte 2 = 17–20.
        for (var i = 0; i < data.Count; i++)
        {
            var b = data[i];
            for (var bit = 0; bit < 8; bit++)
            {
                if ((b & (0x80 >> bit)) != 0)
                {
                    var pid = (byte)((i * 8) + bit + 1);
                    if (pid >= 1 && pid <= 20)
                    {
                        pids.Add(pid);
                    }
                }
            }
        }

        return pids;
    }

    /// <summary>Läser live data för ett Mode 01-PID och returnerar dekoderat värde.</summary>
    public async Task<SensorReading> ReadPidAsync(
        SensorDefinition sensor,
        CancellationToken cancellationToken = default)
    {
        if (sensor.ObdPid is null)
        {
            throw new ObdIIServiceException($"Sensorn '{sensor.Key}' har inget OBD-II PID.");
        }

        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);

        var result = await _client.SendRequestAsync(
            new ObdIIRequest(ObdIIMode.ShowCurrentData, (byte)sensor.ObdPid.Value),
            timeout: TimeSpan.FromSeconds(2),
            cancellationToken).ConfigureAwait(false);

        if (!result.Success || result.Response is null)
        {
            throw new ObdIIServiceException($"Kunde inte läsa PID 0x{sensor.ObdPid.Value:X2}: {result.Message}");
        }

        var value = ObdIIProtocol.DecodePidValue(result.Response.Data.ToArray(), sensor.Scale, sensor.Offset);

        return new SensorReading
        {
            Key = sensor.Key,
            Value = value,
            Unit = sensor.Unit,
            RecordedUtc = DateTimeOffset.UtcNow
        };
    }

    /// <summary>Läser bekräftade felkoder (Mode 03).</summary>
    public async Task<IReadOnlyList<DtcRecord>> ReadConfirmedDtcsAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);

        var result = await _client.SendRequestAsync(
            new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00),
            timeout: TimeSpan.FromSeconds(2),
            cancellationToken).ConfigureAwait(false);

        if (!result.Success || result.Response is null)
        {
            throw new ObdIIServiceException($"Kunde inte läsa bekräftade felkoder: {result.Message}");
        }

        return ParseDtcs(result.Response.Data);
    }

    /// <summary>Läser väntande felkoder (Mode 07).</summary>
    public async Task<IReadOnlyList<DtcRecord>> ReadPendingDtcsAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);

        var result = await _client.SendRequestAsync(
            new ObdIIRequest(ObdIIMode.ShowPendingDTCs, 0x00),
            timeout: TimeSpan.FromSeconds(2),
            cancellationToken).ConfigureAwait(false);

        if (!result.Success || result.Response is null)
        {
            throw new ObdIIServiceException($"Kunde inte läsa väntande felkoder: {result.Message}");
        }

        return ParseDtcs(result.Response.Data);
    }

    /// <summary>Läser fordonseinformation (Mode 09).</summary>
    public async Task<string> ReadVinAsync(CancellationToken cancellationToken = default)
    {
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);

        var result = await _client.SendRequestAsync(
            new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02),
            timeout: TimeSpan.FromSeconds(2),
            cancellationToken).ConfigureAwait(false);

        if (!result.Success || result.Response is null)
        {
            throw new ObdIIServiceException($"Kunde inte läsa VIN: {result.Message}");
        }

        // VIN är ASCII-kodad i data efter mode- och PID-byten.
        return Encoding.ASCII.GetString(result.Response.Data.ToArray()).TrimEnd('\0');
    }

    /// <summary>Läser frysbild (Mode 02). Returnerar rådata för angivet PID.</summary>
    public async Task<IReadOnlyList<byte>> ReadFreezeFrameAsync(
        byte pid,
        CancellationToken cancellationToken = default)
    {
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);

        var result = await _client.SendRequestAsync(
            new ObdIIRequest(ObdIIMode.ShowFreezeFrameData, pid),
            timeout: TimeSpan.FromSeconds(2),
            cancellationToken).ConfigureAwait(false);

        if (!result.Success || result.Response is null)
        {
            throw new ObdIIServiceException($"Kunde inte läsa frysbild för PID 0x{pid:X2}: {result.Message}");
        }

        return result.Response.Data.ToList();
    }

    private static IReadOnlyList<DtcRecord> ParseDtcs(IReadOnlyList<byte> data)
    {
        var dtcs = new List<DtcRecord>();
        // Varje DTC är 3 bytes: high, low, status.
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

    private async Task EnsureOpenAsync(CancellationToken cancellationToken)
    {
        if (!_client.IsOpen)
        {
            await _client.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}

/// <summary>Undantag från OBD-II-tjänsten.</summary>
public sealed class ObdIIServiceException : Exception
{
    public ObdIIServiceException(string message) : base(message) { }
}
