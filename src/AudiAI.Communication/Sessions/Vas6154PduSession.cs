using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Pdu;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Core.Uds;

namespace AudiAI.Communication.Sessions;

/// <summary>
/// VAS 6154 session over VW's ISO 22900-2 D-PDU API (<c>PDUAPI_VW.dll</c>).
/// Strictly read-only: OBD modes 01/02/09, UDS <c>0x22</c> and <c>0x19 0x02</c>.
/// Every other request is refused locally, before anything is sent to the vehicle.
/// Requests are serialised; a timeout cancels the ComPrimitive and is reported honestly.
/// </summary>
internal sealed class Vas6154PduSession : IDiagnosticSession
{
    // Application-assigned tag for the only entry on this physical link.
    private const uint ResponseIdentifier = 1;
    private const string NoEcuReply = "Inget svar från ECU (kommunikationen avslutades).";

    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(5);

    private readonly IPduApi _api;
    private readonly Action<string>? _trace;
    private readonly (uint Request, uint Response) _address;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private uint _hMod;
    private uint _hCll;
    private bool _constructed;
    private bool _moduleConnected;
    private bool _cllCreated;
    private bool _connected;
    private bool _disposed;

    internal Vas6154PduSession(IPduApi api, Action<string>? trace = null,
        (uint Request, uint Response)? physicalAddress = null)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _trace = trace;
        _address = physicalAddress ?? (PduConstants.ObdRequestCanId, PduConstants.ObdResponseCanId);
        if (_address.Request is 0 or > 0x7FF or 0x7DF || _address.Response is 0 or > 0x7FF ||
            _address.Request == _address.Response)
        {
            throw new ArgumentOutOfRangeException(nameof(physicalAddress), "An explicit 11-bit physical CAN pair is required.");
        }
    }

    public Guid Id { get; } = Guid.NewGuid();

    public string InterfaceName => "VAS 6154";

    public bool IsOpen => !_disposed && _connected;

    /// <summary>D-PDU sessions are always physical hardware.</summary>
    public bool IsSimulated => false;

    public UdsReadRoute? UdsReadRoute => IsOpen
        ? new((int)_address.Request, (int)_address.Response, "D-PDU · ISO-TP")
        : null;

    internal bool HasVerifiedEcuResponse { get; private set; }

    /// <summary>
    /// True once <c>PDUModuleConnect</c> has succeeded. The session manager uses this to avoid
    /// masking a real D-PDU failure with a fallback to another transport.
    /// </summary>
    public bool ModuleConnected { get; private set; }
    internal bool AmbiguousModuleSelection { get; private set; }

    public async Task<OperationResult> OpenAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsOpen)
            {
                return OperationResult.Ok("Sessionen är redan öppen.");
            }

            if (_disposed)
            {
                return OperationResult.Failed("Sessionen är avslutad.");
            }

            var result = OpenCore(cancellationToken);
            if (!result.Success)
            {
                return OperationResult.Failed(WithCleanupError(result.Message, Cleanup()));
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            Cleanup();
            throw;
        }
        catch (Exception ex)
        {
            return OperationResult.Failed(WithCleanupError($"D-PDU API-fel: {ex.Message}", Cleanup()));
        }
        finally
        {
            _gate.Release();
        }
    }

    private OperationResult OpenCore(CancellationToken cancellationToken)
    {
        // Tracks whether this attempt reached PDUModuleConnect; the manager uses it after a
        // failure to decide whether a different transport could possibly help.
        ModuleConnected = false;
        AmbiguousModuleSelection = false;

        cancellationToken.ThrowIfCancellationRequested();
        var result = _api.Construct();
        Trace("PDUConstruct", result);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult.Failed($"PDUConstruct misslyckades (0x{result:X8}).");
        }

        _constructed = true;

        cancellationToken.ThrowIfCancellationRequested();
        var modules = _api.GetModules();
        if (!modules.Success)
        {
            _trace?.Invoke($"PDUGetModuleIds=misslyckades ({modules.Message})");
            return OperationResult.Failed(modules.Message);
        }

        _trace?.Invoke(
            $"PDUGetModuleIds=0x{PduConstants.StatusNoError:X8} moduler={modules.Value!.Count}");

        var candidates = modules.Value!.Where(IsVasModule).ToArray();
        if (candidates.Length == 0)
        {
            return OperationResult.Failed(
                "Ingen VAS 6154 hittades via D-PDU API. Anslut kabeln och försök igen.");
        }

        var available = candidates.Where(module => module.Status == PduConstants.ModuleStatusAvailable).ToArray();
        if (available.Length > 1)
        {
            AmbiguousModuleSelection = true;
            return OperationResult.Failed("Flera tillgängliga VAS 6154-moduler hittades. Anslut endast den avsedda adaptern.");
        }

        var module = available.Length == 1 ? available[0] : candidates[0];
        _trace?.Invoke(
            $"VAS-modul: typ=0x{module.ModuleTypeId:X} hMod=0x{module.HMod:X8} " +
            $"status=0x{module.Status:X8}");

        if (available.Length == 0)
        {
            return OperationResult.Failed(
                $"VAS 6154 hittades men är inte tillgänglig (status 0x{module.Status:X8}).");
        }

        _hMod = module.HMod;

        cancellationToken.ThrowIfCancellationRequested();
        result = _api.ModuleConnect(_hMod);
        Trace("PDUModuleConnect", result);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult.Failed(
                $"PDUModuleConnect misslyckades (0x{result:X8}). {DescribeLastError()}");
        }

        _moduleConnected = true;
        ModuleConnected = true;
        cancellationToken.ThrowIfCancellationRequested();

        // A ComLogicalLink is only valid when the module is in PDU_MODST_READY (0x8060).
        var statusResult = _api.GetStatus(
            _hMod,
            PduConstants.HandleUndefined,
            PduConstants.HandleUndefined,
            out var moduleState,
            out var statusExtraInfo);
        if (statusResult != PduConstants.StatusNoError)
        {
            Trace("PDUGetStatus", statusResult);
            return OperationResult.Failed(
                $"PDUGetStatus misslyckades (0x{statusResult:X8}). {DescribeLastError()}");
        }

        _trace?.Invoke(
            $"PDUGetStatus=0x{statusResult:X8} status=0x{moduleState:X8} " +
            $"extra=0x{statusExtraInfo:X8}");

        if (moduleState != PduConstants.ModuleStatusReady)
        {
            return OperationResult.Failed(
                "VAS 6154 är ansluten men inte redo för kommunikation " +
                $"(status 0x{moduleState:X8}, extra 0x{statusExtraInfo:X8}).");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!TryGetObjectId(PduConstants.ObjectTypeBusType, PduConstants.BusTypeCan, out var busTypeId, out var error)
            || !TryGetObjectId(PduConstants.ObjectTypeProtocol, PduConstants.ProtocolIsoTp, out var protocolId, out error)
            || !TryGetObjectId(PduConstants.ObjectTypePinType, PduConstants.PinTypeHigh, out var pinHighId, out error)
            || !TryGetObjectId(PduConstants.ObjectTypePinType, PduConstants.PinTypeLow, out var pinLowId, out error)
            || !TryGetObjectId(PduConstants.ObjectTypeComParam, PduConstants.ComParamCanPhysReqId, out var requestId, out error)
            || !TryGetObjectId(PduConstants.ObjectTypeComParam, PduConstants.ComParamCanRespUsdtId, out var responseId, out error))
        {
            return OperationResult.Failed(error!);
        }

        var pins = new List<PduPin>
        {
            new(6, pinHighId),
            new(14, pinLowId),
        };

        cancellationToken.ThrowIfCancellationRequested();
        result = _api.CreateComLogicalLink(
            _hMod,
            busTypeId,
            protocolId,
            pins,
            PduConstants.IdUndefined,
            out _hCll);
        Trace("PDUCreateComLogicalLink", result);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult.Failed(
                $"PDUCreateComLogicalLink misslyckades (0x{result:X8}). {DescribeLastError()}");
        }

        _cllCreated = true;

        cancellationToken.ThrowIfCancellationRequested();
        var addressResult = ConfigurePhysicalAddress(requestId, responseId, cancellationToken);
        if (!addressResult.Success)
        {
            return addressResult;
        }

        cancellationToken.ThrowIfCancellationRequested();
        result = _api.Connect(_hMod, _hCll);
        Trace("PDUConnect", result);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult.Failed(
                $"PDUConnect misslyckades (0x{result:X8}). {DescribeLastError()}");
        }

        _connected = true;
        cancellationToken.ThrowIfCancellationRequested();
        return OperationResult.Ok("D-PDU-länken är öppen. ECU-svar är ännu ej verifierat.");
    }

    private static bool IsVasModule(PduModuleInfo module) =>
        module.ModuleTypeId == PduConstants.Vas6154ModuleTypeId ||
        module.Name.Contains("VAS6154", StringComparison.OrdinalIgnoreCase);

    private bool TryGetObjectId(uint objectType, string shortName, out uint objectId, out string? error)
    {
        var result = _api.GetObjectId(objectType, shortName, out objectId);
        if (result == PduConstants.StatusNoError)
        {
            _trace?.Invoke($"PDUGetObjectId('{shortName}')=0x{result:X8} id=0x{objectId:X8}");
            error = null;
            return true;
        }

        _trace?.Invoke($"PDUGetObjectId('{shortName}')=0x{result:X8}");
        error = $"PDUGetObjectId('{shortName}') misslyckades (0x{result:X8}).";
        return false;
    }

    private OperationResult ConfigurePhysicalAddress(uint requestId, uint responseId, CancellationToken cancellationToken)
    {
        var template = _api.GetUniqueResponseTemplate(_hMod, _hCll);
        if (!template.Success)
        {
            return OperationResult.Failed($"{template.Message} {DescribeLastError()}");
        }
        Trace("PDUGetUniqueRespIdTable", PduConstants.StatusNoError);

        var parameters = new List<PduUniqueParameter>(template.Value!);
        var requestIndex = parameters.FindIndex(parameter => parameter.Id == requestId);
        var responseIndex = parameters.FindIndex(parameter => parameter.Id == responseId);
        if (requestIndex < 0 || responseIndex < 0 || requestIndex == responseIndex)
        {
            return OperationResult.Failed("URID-mallen saknar de fysiska CAN-adressparametrarna.");
        }

        parameters[requestIndex] = new(requestId, _address.Request);
        parameters[responseIndex] = new(responseId, _address.Response);
        cancellationToken.ThrowIfCancellationRequested();
        var result = _api.SetUniqueResponse(_hMod, _hCll, ResponseIdentifier, parameters);
        _trace?.Invoke($"PDUSetUniqueRespIdTable=0x{result:X8} CAN=0x{_address.Request:X3}/0x{_address.Response:X3} URID={ResponseIdentifier}");
        return result == PduConstants.StatusNoError
            ? OperationResult.Ok()
            : OperationResult.Failed($"PDUSetUniqueRespIdTable misslyckades (0x{result:X8}). {DescribeLastError()}");
    }

    private void Trace(string step, uint result) =>
        _trace?.Invoke($"{step}=0x{result:X8}");

    private string DescribeLastError()
    {
        var result = _api.GetLastError(
            _hMod,
            _cllCreated ? _hCll : PduConstants.HandleUndefined,
            out var errorCode,
            out var extraErrorInfo);
        _trace?.Invoke(
            $"PDUGetLastError=0x{result:X8} fel=0x{errorCode:X8} extra=0x{extraErrorInfo:X8}");
        return result == PduConstants.StatusNoError
            ? $"PDUGetLastError: 0x{errorCode:X8} (extra 0x{extraErrorInfo:X8})."
            : $"PDUGetLastError misslyckades (0x{result:X8}).";
    }

    public async Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var error = Cleanup();
            return error is null ? OperationResult.Ok() : OperationResult.Failed(error);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ObdIIResult> SendObdRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Mode is not (0x01 or 0x02 or 0x09))
        {
            return ObdIIResult.Failed(
                "Endast läsning stöds: OBD-läge 01, 02 och 09. Förfrågan avvisades lokalt och skickades inte.");
        }

        var payload = ObdIIProtocol.Encode(request);
        if (payload is not ([0x01 or 0x09, _] or [0x02, _] or [0x02, _, _]))
        {
            return ObdIIResult.Failed("Ogiltig nyttolastlängd för OBD-läsning. Förfrågan skickades inte.");
        }

        var message = await SendAndReceiveAsync(
            (int)_address.Request,
            payload,
            timeout,
            cancellationToken).ConfigureAwait(false);
        if (!message.Success)
        {
            return ObdIIResult.Failed(message.Message);
        }

        return ObdResponseParser.Parse(message.Value!, request.Mode);
    }

    public async Task<UdsResult> SendUdsRequestAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var request = (byte[])payload.Clone();
        if (!UdsProtocol.IsReadOnlyRequest(request))
        {
            return UdsResult.Failed(
                "Endast läsning stöds: 0x22 (ReadDataByIdentifier) och 0x19 0x02 " +
                "(ReadDtcByStatusMask). Förfrågan avvisades lokalt och skickades inte.");
        }

        var message = await SendAndReceiveAsync(canId, request, timeout, cancellationToken)
            .ConfigureAwait(false);
        if (!message.Success)
        {
            return message.Message == NoEcuReply
                ? UdsResult.NoResponse(message.Message)
                : UdsResult.Failed(message.Message);
        }

        var data = message.Value!;
        if (data.Length >= 3 && data[0] == 0x7F)
        {
            return UdsResult.Negative(
                data,
                $"NRC 0x{data[2]:X2} for service 0x{data[1]:X2}.");
        }

        return UdsResult.Ok(data);
    }

    /// <summary>
    /// Read-only battery voltage is not exposed by a documented D-PDU API call; always null
    /// (never sends anything to the vehicle).
    /// </summary>
    public Task<int?> ReadBatteryMillivoltsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<int?>(null);

    private async Task<OperationResult<byte[]>> SendAndReceiveAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        var budget = timeout ?? DefaultTimeout;
        if (budget <= TimeSpan.Zero || budget.TotalMilliseconds > int.MaxValue)
        {
            return OperationResult<byte[]>.Failed("Ogiltig tidsgräns för D-PDU-förfrågan.");
        }

        var stopwatch = Stopwatch.StartNew();
        var acquired = false;
        try
        {
            acquired = await _gate.WaitAsync(budget, cancellationToken).ConfigureAwait(false);
            if (!acquired || stopwatch.Elapsed >= budget)
            {
                return OperationResult<byte[]>.Failed("Tidsgräns överskriden före sändning.");
            }

            if (!IsOpen)
            {
                return OperationResult<byte[]>.Failed("Ingen öppen session.");
            }

            if (canId != _address.Request)
            {
                return OperationResult<byte[]>.Failed(
                    $"CAN-id 0x{canId:X3} saknar bekräftad adressering på den öppna D-PDU-länken.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            var startResult = _api.StartSendReceive(_hMod, _hCll, payload, ResponseIdentifier, out var hCop);
            Trace("PDUStartComPrimitive", startResult);
            if (startResult != PduConstants.StatusNoError)
            {
                return OperationResult<byte[]>.Failed(
                    $"PDUStartComPrimitive misslyckades (0x{startResult:X8}). {DescribeLastError()}");
            }

            var response = await WaitForResponseAsync(hCop, payload, stopwatch, budget, cancellationToken)
                .ConfigureAwait(false);
            if (!response.Success)
            {
                return OperationResult<byte[]>.Failed(response.Message);
            }

            HasVerifiedEcuResponse = true;
            _trace?.Invoke($"ECU-svar verifierat för CAN=0x{_address.Response:X3} URID={response.Value.UniqueResponseIdentifier} SID=0x{payload[0]:X2}");
            return OperationResult<byte[]>.Ok(response.Value.Data);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<byte[]>.Failed("Åtgärden avbröts.");
        }
        catch (Exception ex)
        {
            return OperationResult<byte[]>.Failed($"D-PDU API-fel: {ex.Message}");
        }
        finally
        {
            if (acquired)
            {
                _gate.Release();
            }
        }
    }

    private async Task<OperationResult<PduEvent>> WaitForResponseAsync(
        uint hCop, byte[] request, Stopwatch stopwatch, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var finished = false;
        PduEvent? response = null;
        string? rejected = null;
        string? nativeError = null;
        try
        {
            while (stopwatch.Elapsed < timeout)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var result = _api.GetEventItem(_hMod, _hCll, out var item);
                if (result == PduConstants.ErrEventQueueEmpty)
                {
                    var remaining = timeout - stopwatch.Elapsed;
                    if (remaining > TimeSpan.Zero)
                    {
                        await Task.Delay(remaining < PollInterval ? remaining : PollInterval, cancellationToken)
                            .ConfigureAwait(false);
                    }
                    continue;
                }

                if (result != PduConstants.StatusNoError)
                {
                    Trace("PDUGetEventItem", result);
                    return OperationResult<PduEvent>.Failed(
                        $"PDUGetEventItem misslyckades (0x{result:X8}). {DescribeLastError()}");
                }

                if (item.HCop == PduConstants.HandleUndefined && item.ItemType == PduConstants.ItemTypeError)
                {
                    nativeError ??= DescribeError(item);
                }

                if (item.HCop != hCop)
                {
                    continue;
                }

                finished = item.ItemType == PduConstants.ItemTypeStatus &&
                    item.Status is PduConstants.CoPStatusFinished or PduConstants.CoPStatusCancelled;
                cancellationToken.ThrowIfCancellationRequested();
                if (stopwatch.Elapsed >= timeout)
                {
                    break;
                }

                switch (item.ItemType)
                {
                    case PduConstants.ItemTypeResult:
                        if (item.UniqueResponseIdentifier != ResponseIdentifier)
                        {
                            rejected = $"Svar från obekräftad ECU (URID {item.UniqueResponseIdentifier?.ToString("X8") ?? "saknas"}).";
                        }
                        else if (!MatchesRequest(request, item.Data))
                        {
                            rejected = "ECU-svaret matchar inte begärd diagnostiktjänst eller identifierare.";
                        }
                        else if (item.Data[0] == 0x7F && item.Data[2] == 0x78)
                        {
                            rejected = "ECU rapporterade väntande svar (NRC 0x78) utan slutligt svar.";
                        }
                        else
                        {
                            response = item;
                        }
                        break;

                    case PduConstants.ItemTypeError:
                        // The failed primitive can still report FINISHED on the same event queue.
                        nativeError ??= DescribeError(item);
                        break;

                    case PduConstants.ItemTypeStatus when item.Status == PduConstants.CoPStatusFinished:
                        if (nativeError is not null)
                        {
                            return OperationResult<PduEvent>.Failed(nativeError);
                        }
                        return response is { } verified
                            ? OperationResult<PduEvent>.Ok(verified)
                            : OperationResult<PduEvent>.Failed(rejected ?? NoEcuReply);

                    case PduConstants.ItemTypeStatus when item.Status == PduConstants.CoPStatusCancelled:
                        return OperationResult<PduEvent>.Failed(nativeError ?? "Förfrågan avbröts av D-PDU API.");
                }
            }

            return OperationResult<PduEvent>.Failed(
                $"Tidsgräns överskriden före avslutad kommunikation. {nativeError ?? rejected}".TrimEnd());
        }
        finally
        {
            if (!finished)
            {
                var cancelError = RunCleanupStep(
                    "PDUCancelComPrimitive", () => _api.CancelComPrimitive(_hMod, _hCll, hCop));
                if (cancelError is not null)
                {
                    // The primitive could still be active. A fresh link is required before reuse.
                    Cleanup();
                }
            }
        }
    }

    private static bool MatchesRequest(byte[] request, byte[] response)
    {
        if (response.Length < 3)
        {
            return false;
        }

        if (response[0] == 0x7F)
        {
            return response[1] == request[0];
        }

        if (response[0] != request[0] + 0x40 || response[1] != request[1])
        {
            return false;
        }

        return request[0] switch
        {
            0x01 when request[1] % 0x20 == 0 || request[1] == 0x01 => response.Length == 6,
            0x01 when request[1] is 0x0C or ObdIIProtocol.ControlModuleVoltagePid => response.Length == 4,
            0x02 => response.Length >= 4 && (request.Length < 3 || response[2] == request[2]),
            0x22 => response.Length >= 4 && response[2] == request[2],
            _ => true,
        };
    }

    private static string DescribeError(PduEvent item) =>
        $"D-PDU rapporterade en felhändelse (0x{item.ErrorCode:X8}, extra 0x{item.ExtraErrorInfo:X8}).";

    /// <summary>Releases native resources in the reverse order of acquisition.</summary>
    private string? Cleanup()
    {
        var errors = new List<string>();
        void Release(string step, Func<uint> action)
        {
            if (RunCleanupStep(step, action) is { } error)
            {
                errors.Add(error);
            }
        }

        HasVerifiedEcuResponse = false;
        if (_connected)
        {
            _connected = false;
            Release("PDUDisconnect", () => _api.Disconnect(_hMod, _hCll));
        }

        if (_cllCreated)
        {
            _cllCreated = false;
            Release("PDUDestroyComLogicalLink", () => _api.DestroyComLogicalLink(_hMod, _hCll));
        }

        if (_moduleConnected)
        {
            _moduleConnected = false;
            Release("PDUModuleDisconnect", () => _api.ModuleDisconnect(_hMod));
        }

        if (_constructed)
        {
            _constructed = false;
            Release("PDUDestruct", _api.Destruct);
        }

        _hMod = 0;
        _hCll = 0;
        return errors.Count == 0 ? null : string.Join(" ", errors);
    }

    private string? RunCleanupStep(string step, Func<uint> action)
    {
        try
        {
            var result = action();
            Trace(step, result);
            return result == PduConstants.StatusNoError ? null : $"{step} misslyckades (0x{result:X8}).";
        }
        catch (Exception ex)
        {
            var error = $"{step} misslyckades: {ex.Message}";
            _trace?.Invoke(error);
            return error;
        }
    }

    private static string WithCleanupError(string message, string? cleanupError) =>
        cleanupError is null ? message : $"{message} {cleanupError}";

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Cleanup();
            _api.Dispose();
        }
        finally
        {
            _gate.Release();
        }
    }
}
