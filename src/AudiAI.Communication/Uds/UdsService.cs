using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Core.Uds;

namespace AudiAI.Communication.Uds;

/// <summary>
/// Read-only UDS reader. It attaches to an already open diagnostic session (it never opens
/// one itself), serialises every request through a single gate, and only ever encodes
/// <c>0x22 ReadDataByIdentifier</c> and <c>0x19 0x02 ReadDtcByStatusMask</c>. Any other
/// service is refused locally and nothing is sent to the vehicle.
/// </summary>
public sealed class UdsService : IAutoScanUdsService
{
    /// <summary>VAG/OBD engine ECU request id; the response arrives on 0x7E8.</summary>
    public const int EngineCanId = 0x7E0;

    public const ushort VinDid = 0xF190;

    private const string NoSessionMessage = "Ingen öppen session.";

    private readonly IDiagnosticSessionManager _sessions;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _interfaceId;
    private volatile bool _isOpen;

    public UdsService(IDiagnosticSessionManager sessions)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
    }

    /// <summary>True when an already open session was found at the last <see cref="AttachAsync"/>.</summary>
    public bool IsOpen => _isOpen;

    public async Task<UdsReadContext?> FindReadContextAsync(CancellationToken cancellationToken = default)
    {
        var interfaces = await _sessions.GetAvailableInterfaces(cancellationToken).ConfigureAwait(false);
        UdsReadContext? context = null;
        var openCount = 0;
        foreach (var descriptor in interfaces.DistinctBy(item => item.Id))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_sessions.TryGetOpenSession(descriptor.Id) is not { } session)
            {
                continue;
            }

            if (++openCount > 1)
            {
                return null;
            }

            if (session.UdsReadRoute is { } route)
            {
                context = new UdsReadContext(session, new AutoScanSource(session.Id, descriptor.Id, descriptor.DisplayName, route));
            }
        }

        return context;
    }

    public bool IsCurrent(UdsReadContext context) => context.Session.IsOpen
        && ReferenceEquals(context.Session, _sessions.TryGetOpenSession(context.Source.InterfaceId));

    /// <summary>
    /// Finds an open diagnostic session and attaches to it. Opens no connection and sends
    /// nothing to the vehicle.
    /// </summary>
    public async Task AttachAsync(CancellationToken cancellationToken = default)
    {
        var interfaces = await _sessions
            .GetAvailableInterfaces(cancellationToken)
            .ConfigureAwait(false);

        foreach (var descriptor in interfaces)
        {
            if (await _sessions.TryGetSessionIsOpen(descriptor.Id, cancellationToken).ConfigureAwait(false))
            {
                _interfaceId = descriptor.Id;
                _isOpen = true;
                return;
            }
        }

        _interfaceId = null;
        _isOpen = false;
    }

    // Explicit interface implementations so both routes share one gate and one attach state.

    /// <summary>
    /// Sends a read-only UDS request. Only 0x22 and 0x19 0x02 are accepted; anything else is
    /// refused locally (no session is touched). No open session → failed result, no traffic.
    /// </summary>
    public Task<UdsResult> SendReadOnlyAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        SendReadOnlyCoreAsync(canId, payload, timeout, cancellationToken, null);

    private async Task<UdsResult> SendReadOnlyCoreAsync(
        int canId, byte[] payload, TimeSpan? timeout, CancellationToken cancellationToken, UdsReadContext? context)
    {
        ArgumentNullException.ThrowIfNull(payload);

        if (!UdsProtocol.IsReadOnlyRequest(payload))
        {
            return UdsResult.Failed(
                "Endast läsning stöds: 0x22 (ReadDataByIdentifier) och 0x19 0x02 " +
                "(ReadDtcByStatusMask). Förfrågan avvisades lokalt och skickades inte.");
        }

        if (context is null && (!_isOpen || _interfaceId is null))
        {
            return UdsResult.Failed(NoSessionMessage);
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (context is not null)
            {
                if (!IsCurrent(context))
                {
                    return UdsResult.Failed(NoSessionMessage);
                }

                if (context.Source.Route.RequestCanId != canId)
                {
                    return UdsResult.Failed("Adressen ligger utanför den dokumenterade läsrutten.");
                }

                var boundResult = await context.Session.SendUdsRequestAsync(canId, payload, timeout, cancellationToken)
                    .ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return IsCurrent(context) ? boundResult : UdsResult.Failed(NoSessionMessage);
            }

            var interfaceId = _interfaceId;
            if (!_isOpen || interfaceId is null)
            {
                return UdsResult.Failed(NoSessionMessage);
            }

            var result = await _sessions
                .SendUdsRequestAsync(interfaceId, canId, payload, timeout, cancellationToken)
                .ConfigureAwait(false);

            if (!result.Success && IsSessionClosed(result.Message))
            {
                // The session died under the request; report honestly next time.
                _isOpen = false;
                _interfaceId = null;
            }

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Reads the VIN with UDS 0x22 0xF190.</summary>
    public Task<ReadResult<string>> ReadVinUdsAsync(
        int canId = EngineCanId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        ReadVinCoreAsync(canId, timeout, cancellationToken, null);

    public Task<ReadResult<string>> ReadVinUdsAsync(UdsReadContext context, TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        ReadVinCoreAsync(context.Source.Route.RequestCanId, timeout, cancellationToken, context);

    private async Task<ReadResult<string>> ReadVinCoreAsync(
        int canId, TimeSpan? timeout, CancellationToken cancellationToken, UdsReadContext? context)
    {
        var result = await SendReadOnlyCoreAsync(
            canId,
            UdsProtocol.EncodeReadDataByIdentifier(VinDid),
            timeout,
            cancellationToken, context).ConfigureAwait(false);

        var failure = MapFailure<string>(result, 0x22);
        if (failure is not null)
        {
            return failure;
        }

        var data = result.Data;
        if (data.Count < 3 || data[0] != 0x62 || ((data[1] << 8) | data[2]) != VinDid)
        {
            return ReadResult<string>.Error("Oväntat svar på VIN-förfrågan (fel service eller DID).");
        }

        var vin = Encoding.ASCII
            .GetString(data.Skip(3).ToArray())
            .Trim('\0', ' ');

        return VehicleIdentificationNumber.IsValid(vin)
            ? ReadResult<string>.Live(vin)
            : ReadResult<string>.Error("ECU-svaret innehöll inget giltigt VIN.") with { CorrelatedResponse = true };
    }

    /// <summary>Reads stored/pending DTCs with UDS 0x19 0x02.</summary>
    public Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadDtcsUdsAsync(
        byte mask = 0xFF,
        int canId = EngineCanId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) => ReadDtcsCoreAsync(mask, canId, timeout, cancellationToken, null);

    public Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadDtcsUdsAsync(UdsReadContext context, byte mask = 0xFF,
        TimeSpan? timeout = null, CancellationToken cancellationToken = default) =>
        ReadDtcsCoreAsync(mask, context.Source.Route.RequestCanId, timeout, cancellationToken, context);

    private async Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadDtcsCoreAsync(
        byte mask, int canId, TimeSpan? timeout, CancellationToken cancellationToken, UdsReadContext? context)
    {
        var result = await SendReadOnlyCoreAsync(
            canId,
            UdsProtocol.EncodeReadDtcByStatusMask(mask),
            timeout,
            cancellationToken, context).ConfigureAwait(false);

        var failure = MapFailure<IReadOnlyList<DtcRecord>>(result, 0x19);
        if (failure is not null)
        {
            return failure;
        }

        var data = result.Data;
        if (data.Count < 3 || data[0] != 0x59 || data[1] != 0x02)
        {
            return ReadResult<IReadOnlyList<DtcRecord>>.Error(
                "Oväntat svar på DTC-förfrågan (fel service eller subfunktion).");
        }

        // 59 02 <statusAvailabilityMask> then three DTC bytes and one status byte per record.
        if ((data.Count - 3) % 4 != 0)
        {
            return ReadResult<IReadOnlyList<DtcRecord>>.Error("DTC-svaret har fel längd.");
        }
        if ((data[2] & mask) == 0)
        {
            return ReadResult<IReadOnlyList<DtcRecord>>.Unsupported("Inga efterfrågade DTC-statusbitar stöds.")
                with { CorrelatedResponse = true };
        }

        var records = new List<DtcRecord>();
        for (var offset = 3; offset < data.Count; offset += 4)
        {
            var status = data[offset + 3];

            records.Add(new DtcRecord
            {
                Code = $"0x{data[offset]:X2}{data[offset + 1]:X2}{data[offset + 2]:X2}",
                Status = DecodeDtcStatus(status),
                UdsStatusByte = status,
                Ecu = $"0x{canId:X3}"
            });
        }

        return ReadResult<IReadOnlyList<DtcRecord>>.Live(records);
    }

    /// <summary>Reads a single Data Identifier (DID) via UDS 0x22.</summary>
    public async Task<ReadResult<string>> ReadDidAsync(
        ushort did,
        int canId = EngineCanId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var result = await SendReadOnlyAsync(
            canId,
            UdsProtocol.EncodeReadDataByIdentifier(did),
            timeout,
            cancellationToken).ConfigureAwait(false);

        var failure = MapFailure<string>(result, 0x22);
        if (failure is not null)
        {
            return failure;
        }

        var data = result.Data;
        if (data.Count < 3 || data[0] != 0x62 || ((data[1] << 8) | data[2]) != did)
        {
            return ReadResult<string>.Error($"Oväntat svar på DID 0x{did:X4}-förfrågan (fel service eller DID).");
        }

        var value = Encoding.ASCII
            .GetString(data.Skip(3).ToArray())
            .Trim('\0', ' ');

        return value.Length == 0
            ? ReadResult<string>.Error($"ECU svarade utan data för DID 0x{did:X4}.")
            : ReadResult<string>.Live(value);
    }

    private static DtcStatus DecodeDtcStatus(byte status)
    {
        // ISO 14229 status byte: 0x08 confirmedDTC, 0x04 pendingDTC.
        if ((status & 0x08) != 0)
        {
            return DtcStatus.Stored;
        }

        if ((status & 0x04) != 0)
        {
            return DtcStatus.Pending;
        }

        return DtcStatus.Unknown;
    }

    private static ReadResult<T>? MapFailure<T>(UdsResult result, byte expectedService) where T : class
    {
        if (result.Success)
        {
            return null;
        }

        if (IsSessionClosed(result.Message))
        {
            return ReadResult<T>.Disconnected();
        }
        if (result.NoReply)
        {
            return ReadResult<T>.NoResponse(result.Message);
        }

        if (UdsProtocol.TryParseNegative(result.Data.ToArray(), out var service, out var nrc))
        {
            if (service != expectedService)
            {
                return ReadResult<T>.Error("Negativt svar matchade inte begärd tjänst.");
            }

            var message = $"NRC 0x{nrc:X2} {UdsProtocol.NrcText(nrc)}.";
            return (nrc is 0x11 or 0x12 or 0x31
                ? ReadResult<T>.Unsupported(message)
                : ReadResult<T>.Error(message)) with { CorrelatedResponse = true };
        }

        if (result.Message.Contains("stöds ännu inte", StringComparison.Ordinal))
        {
            return ReadResult<T>.Unsupported(result.Message);
        }

        return ReadResult<T>.Error(result.Message);
    }

    private static bool IsSessionClosed(string message) =>
        message.Equals(NoSessionMessage, StringComparison.Ordinal) ||
        message.Contains("not open", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("No open session", StringComparison.OrdinalIgnoreCase);
}

public sealed class UdsReadContext
{
    internal UdsReadContext(IDiagnosticSession session, AutoScanSource source)
    {
        Session = session;
        Source = source;
    }

    internal IDiagnosticSession Session { get; }
    public AutoScanSource Source { get; }
}
