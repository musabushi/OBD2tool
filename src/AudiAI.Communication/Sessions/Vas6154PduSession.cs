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

internal enum PduIsoTpServices
{
    ObdAndUds,
    Obd,
    Uds
}

/// <summary>
/// VAS 6154 session over VW's ISO 22900-2 D-PDU API (<c>PDUAPI_VW.dll</c>).
/// Strictly read-only: OBD modes 01/02/03/07/09, UDS <c>0x22</c> and <c>0x19 0x02</c>.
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
    private readonly PduIsoTpServices _services;
    private string? _cleanupError;
    private ObdQualificationContext _qualificationContext = ObdQualificationContext.None;
    private ObdScenarioAuthorization? _scenarioAuthorization;

    internal Vas6154PduSession(IPduApi api, Action<string>? trace = null,
        (uint Request, uint Response)? physicalAddress = null,
        PduIsoTpServices services = PduIsoTpServices.ObdAndUds,
        ObdQualificationContext? qualificationContext = null)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _trace = trace;
        if (!Enum.IsDefined(services))
        {
            throw new ArgumentOutOfRangeException(nameof(services));
        }
        _services = services;
        _address = physicalAddress ?? (PduConstants.ObdRequestCanId, PduConstants.ObdResponseCanId);
        if (_address.Request is 0 or > 0x7FF or 0x7DF || _address.Response is 0 or > 0x7FF ||
            _address.Request == _address.Response)
        {
            throw new ArgumentOutOfRangeException(nameof(physicalAddress), "An explicit 11-bit physical CAN pair is required.");
        }

        _qualificationContext = qualificationContext ?? ObdQualificationContext.None;
        if (_qualificationContext.IsQualification)
        {
            _scenarioAuthorization = ObdScenarioAuthorization.For(_qualificationContext.Mode);
        }
    }

    /// <summary>Updates the qualification context for transport-boundary enforcement.</summary>
    internal void UpdateQualificationContext(ObdQualificationContext context)
    {
        _qualificationContext = context;
        if (context.IsQualification)
        {
            _scenarioAuthorization = ObdScenarioAuthorization.For(context.Mode);
        }
        else
        {
            _scenarioAuthorization = null;
        }
    }

    public Guid Id { get; } = Guid.NewGuid();

    public string InterfaceName => "VAS 6154";

    public bool IsOpen => !_disposed && _connected;

    /// <summary>D-PDU sessions are always physical hardware.</summary>
    public bool IsSimulated => false;

    public UdsReadRoute? UdsReadRoute => IsOpen && _services != PduIsoTpServices.Obd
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
            if (_cleanupError is not null)
            {
                return OperationResult.Failed($"En ny D-PDU-session krävs efter städfelet. {_cleanupError}");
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

        // Keep the existing physical ISO-TP link for the OBD and UDS service paths.
        // The vendor's functional OBD profile has a separate initialization and addressing contract.
        var discovered = PduResourceProfile.UdsIsoTp.FindSingle(_api, _hMod, cancellationToken, _trace);
        if (!discovered.Success)
        {
            return OperationResult.Failed(WithLastError(discovered.Message));
        }
        var resource = discovered.Value!;

        cancellationToken.ThrowIfCancellationRequested();
        if (!TryGetObjectId(PduConstants.ObjectTypeComParam, PduConstants.ComParamCanPhysReqId, out var requestId, out var error)
            || !TryGetObjectId(PduConstants.ObjectTypeComParam, PduConstants.ComParamCanRespUsdtId, out var responseId, out error))
        {
            return OperationResult.Failed(error!);
        }

        cancellationToken.ThrowIfCancellationRequested();
        result = _api.CreateComLogicalLink(
            _hMod,
            resource.BusTypeId,
            resource.ProtocolId,
            resource.Pins,
            resource.ResourceId,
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

    private string WithLastError(string message) => $"{message} {DescribeLastError()}".TrimEnd();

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

        // Qualification enforcement at transport boundary - BEFORE any native transmission
        // Also enforce for explicitly invalidated contexts
        if ((_qualificationContext.IsQualification || _qualificationContext.IsInvalidated) && _scenarioAuthorization is not null)
        {
            var authFailure = _qualificationContext.ValidateAuthorization(
                _scenarioAuthorization,
                request,
                Id,
                (int?)_address.Response);
            if (authFailure is not null)
            {
                _trace?.Invoke($"Kvalificering: OBD-förfrågan avvisad vid transportgräns - {authFailure.Message}");
                return authFailure;
            }
        }
        // For invalidated context without scenario authorization (Mode=None), still validate
        else if (_qualificationContext.IsInvalidated)
        {
            var dummyAuth = ObdScenarioAuthorization.For(ObdQualificationMode.None);
            var authFailure = _qualificationContext.ValidateAuthorization(
                dummyAuth,
                request,
                Id,
                (int?)_address.Response);
            if (authFailure is not null)
            {
                _trace?.Invoke($"Kvalificering: OBD-förfrågan avvisad vid transportgräns - {authFailure.Message}");
                return authFailure;
            }
        }

        if (_services == PduIsoTpServices.Uds)
        {
            return ObdIIResult.NotSupported("Den valda D-PDU-länken är avsedd för UDS-läsning.");
        }

        var dtcRead = ObdIIMode.IsDtcRead(request.Mode);
        if (!dtcRead && request.Mode is not (0x01 or 0x02 or 0x09))
        {
            return ObdIIResult.NotSupported(
                "Endast läsning stöds: OBD-läge 01, 02, 03, 07 och 09. Förfrågan avvisades lokalt och skickades inte.");
        }

        var validShape = dtcRead
            ? request.Pid == 0 && request.Data.Count == 0
            : request.HasPid && request.Data.Count <= (request.Mode == 0x02 ? 1 : 0);
        if (!validShape)
        {
            return ObdIIResult.Failed("Ogiltig nyttolastlängd för OBD-läsning. Förfrågan skickades inte.",
                DiagnosticReadFailure.InvalidResponse);
        }

        // Existing callers used PID zero as a placeholder for 03/07. Send only the service byte.
        var payload = dtcRead ? new[] { request.Mode } : ObdIIProtocol.Encode(request);
        var message = await SendAndReceiveAsync(
            (int)_address.Request,
            payload,
            timeout,
            cancellationToken).ConfigureAwait(false);
        if (message.Response is not { } response)
        {
            return ObdIIResult.Failed(message.Message, message.Failure);
        }

        return dtcRead
            ? ObdResponseParser.ParseCanDtcs(response.Data, request.Mode, (int)_address.Response)
            : ObdResponseParser.Parse(response.Data, request.Mode, (int)_address.Response);
    }

    public async Task<UdsResult> SendUdsRequestAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        // Qualification enforcement at transport boundary - UDS rejected during OBD-II qualification
        if (_qualificationContext.IsQualification)
        {
            _trace?.Invoke($"Kvalificering: UDS-förfrågan avvisad vid transportgräns - OBD-II-kvalificering är aktiv");
            return UdsResult.Failed(
                "UDS-trafik är avstängd under kontrollerad OBD-II-kvalificering. Förfrågan skickades inte.");
        }

        if (_services == PduIsoTpServices.Obd)
        {
            return UdsResult.Failed("Den valda D-PDU-länken är avsedd för OBD-läsning.");
        }

        var request = (byte[])payload.Clone();
        if (!UdsProtocol.IsReadOnlyRequest(request))
        {
            return UdsResult.Failed(
                "Endast läsning stöds: 0x22 (ReadDataByIdentifier) och 0x19 0x02 " +
                "(ReadDtcByStatusMask). Förfrågan avvisades lokalt och skickades inte.");
        }

        var message = await SendAndReceiveAsync(canId, request, timeout, cancellationToken)
            .ConfigureAwait(false);
        if (message.Response is not { } response)
        {
            return message.Failure == DiagnosticReadFailure.NoResponse
                ? UdsResult.NoResponse(message.Message)
                : UdsResult.Failed(message.Message);
        }

        var data = response.Data;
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

    private readonly record struct ExchangeResult(
        PduEvent? Response, DiagnosticReadFailure Failure, string Message)
    {
        internal static ExchangeResult Failed(DiagnosticReadFailure failure, string message) => new(null, failure, message);
    }

    private async Task<ExchangeResult> SendAndReceiveAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        var budget = timeout ?? DefaultTimeout;
        if (budget <= TimeSpan.Zero || budget.TotalMilliseconds > int.MaxValue)
        {
            return ExchangeResult.Failed(DiagnosticReadFailure.TransportError, "Ogiltig tidsgräns för D-PDU-förfrågan.");
        }

        var stopwatch = Stopwatch.StartNew();
        var acquired = false;
        try
        {
            acquired = await _gate.WaitAsync(budget, cancellationToken).ConfigureAwait(false);
            if (!acquired || stopwatch.Elapsed >= budget)
            {
                return ExchangeResult.Failed(DiagnosticReadFailure.Timeout, "Tidsgräns överskriden före sändning.");
            }

            if (!IsOpen)
            {
                return ExchangeResult.Failed(DiagnosticReadFailure.TransportError, "Ingen öppen session.");
            }

            if (canId != _address.Request)
            {
                return ExchangeResult.Failed(DiagnosticReadFailure.Unsupported,
                    $"CAN-id 0x{canId:X3} saknar bekräftad adressering på den öppna D-PDU-länken.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            uint startResult;
            uint hCop;
            try
            {
                startResult = _api.StartSendReceive(_hMod, _hCll, payload, ResponseIdentifier, out hCop);
                Trace("PDUStartComPrimitive", startResult);
            }
            catch
            {
                // A failed invocation gives us no reliable information about the queued primitive.
                Cleanup();
                throw;
            }
            if (startResult != PduConstants.StatusNoError)
            {
                return ExchangeResult.Failed(DiagnosticReadFailure.TransportError,
                    $"PDUStartComPrimitive misslyckades (0x{startResult:X8}). {DescribeLastError()}");
            }

            if (hCop is PduConstants.IdUndefined or PduConstants.HandleUndefined)
            {
                Cleanup();
                return ExchangeResult.Failed(DiagnosticReadFailure.TransportError,
                    "PDUStartComPrimitive returnerade inget giltigt CoP-handtag. D-PDU-länken stängdes.");
            }

            var result = await WaitForResponseAsync(hCop, payload, stopwatch, budget, cancellationToken)
                .ConfigureAwait(false);
            if (result.Response is { } response)
            {
                HasVerifiedEcuResponse = true;
                _trace?.Invoke(
                    $"ECU-svar verifierat CAN=0x{_address.Response:X3} CoP=0x{hCop:X8} URID={response.UniqueResponseIdentifier} " +
                    $"SID=0x{payload[0]:X2} tid={stopwatch.ElapsedMilliseconds} ms");
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            return ExchangeResult.Failed(DiagnosticReadFailure.Cancelled, "Åtgärden avbröts.");
        }
        catch (Exception ex)
        {
            return ExchangeResult.Failed(DiagnosticReadFailure.TransportError, $"D-PDU API-fel: {ex.Message}");
        }
        finally
        {
            if (acquired)
            {
                _gate.Release();
            }
        }
    }

    private async Task<ExchangeResult> WaitForResponseAsync(
        uint hCop, byte[] request, Stopwatch stopwatch, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var terminal = false;
        var linkFault = false;
        PduEvent? response = null;
        var rejected = ExchangeResult.Failed(DiagnosticReadFailure.NoResponse, NoEcuReply);
        PduEvent? nativeError = null;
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
                    linkFault = true;
                    Trace("PDUGetEventItem", result);
                    return ExchangeResult.Failed(DiagnosticReadFailure.TransportError,
                        $"PDUGetEventItem misslyckades (0x{result:X8}). {DescribeLastError()}");
                }

                if (item.HCop == PduConstants.HandleUndefined && item.ItemType == PduConstants.ItemTypeError)
                {
                    linkFault = true;
                    nativeError ??= item;
                }

                if (item.HCop != hCop)
                {
                    continue;
                }

                terminal = IsTerminalStatus(item);
                if (terminal)
                {
                    _trace?.Invoke($"CoP=0x{hCop:X8} terminalstatus=0x{item.Status:X8} tid={stopwatch.ElapsedMilliseconds} ms.");
                }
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
                            rejected = ExchangeResult.Failed(DiagnosticReadFailure.InvalidResponse,
                                $"Svar från obekräftad ECU (URID {item.UniqueResponseIdentifier?.ToString("X8") ?? "saknas"}).");
                        }
                        else if (!MatchesRequest(request, item.Data))
                        {
                            var invalidDtcs = ObdIIMode.IsDtcRead(request[0]) && item.Data.Length > 0 &&
                                item.Data[0] == (request[0] | 0x40);
                            rejected = ExchangeResult.Failed(DiagnosticReadFailure.InvalidResponse,
                                invalidDtcs
                                    ? "Ogiltig längd eller DTC-antal i OBD-svaret."
                                    : "ECU-svaret matchar inte begärd diagnostiktjänst eller identifierare.");
                        }
                        else if (item.Data[0] == 0x7F && item.Data[2] == 0x78)
                        {
                            rejected = ExchangeResult.Failed(DiagnosticReadFailure.Timeout,
                                "ECU rapporterade väntande svar (NRC 0x78) utan slutligt svar.");
                        }
                        else
                        {
                            response = item;
                        }
                        break;

                    case PduConstants.ItemTypeError:
                        // The failed primitive can still report FINISHED on the same event queue.
                        nativeError ??= item;
                        break;

                    case PduConstants.ItemTypeStatus when item.Status == PduConstants.CoPStatusFinished:
                        return nativeError is { } finishedError
                            ? NativeFailure(finishedError)
                            : response is { } verified ? new(verified, DiagnosticReadFailure.None, string.Empty) : rejected;

                    case PduConstants.ItemTypeStatus when item.Status == PduConstants.CoPStatusCancelled:
                        return nativeError is { } cancelledError
                            ? NativeFailure(cancelledError)
                            : ExchangeResult.Failed(DiagnosticReadFailure.Cancelled, "Förfrågan avbröts av D-PDU API.");
                }
            }

            var detail = nativeError is { } error
                ? DescribeError(error)
                : rejected.Failure == DiagnosticReadFailure.NoResponse ? string.Empty : rejected.Message;
            return ExchangeResult.Failed(DiagnosticReadFailure.Timeout,
                $"Tidsgräns överskriden före avslutad kommunikation. {detail}".TrimEnd());
        }
        finally
        {
            if (!terminal)
            {
                await CancelOrCloseAsync(hCop).ConfigureAwait(false);
            }
            if (linkFault && IsOpen)
            {
                Cleanup();
            }
        }
    }

    private async Task CancelOrCloseAsync(uint hCop)
    {
        try
        {
            var cancel = _api.CancelComPrimitive(_hMod, _hCll, hCop);
            Trace("PDUCancelComPrimitive", cancel);

            // An invalid handle can race with a queued FINISHED event. Require the event in either case.
            if (cancel is (PduConstants.StatusNoError or PduConstants.ErrInvalidHandle) &&
                await ObserveTerminalEventAsync(hCop).ConfigureAwait(false))
            {
                return;
            }
        }
        catch (Exception ex)
        {
            _trace?.Invoke($"CoP-avbrott misslyckades: {ex.Message}");
        }

        _trace?.Invoke($"CoP=0x{hCop:X8} saknar bekräftad terminalstatus efter avbrott. D-PDU-länken stängs.");
        Cleanup();
    }

    private async Task<bool> ObserveTerminalEventAsync(uint hCop)
    {
        // This is a managed observation budget. The driver can still block inside a native call.
        var budget = TimeSpan.FromMilliseconds(250);
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < budget)
        {
            var status = _api.GetEventItem(_hMod, _hCll, out var item);
            if (status == PduConstants.ErrEventQueueEmpty)
            {
                var remaining = budget - stopwatch.Elapsed;
                if (remaining > TimeSpan.Zero)
                {
                    await Task.Delay(remaining < PollInterval ? remaining : PollInterval).ConfigureAwait(false);
                }
                continue;
            }
            if (status != PduConstants.StatusNoError)
            {
                Trace("PDUGetEventItem efter CoP-avbrott", status);
                return false;
            }
            if (item.HCop == PduConstants.HandleUndefined && item.ItemType == PduConstants.ItemTypeError)
            {
                _trace?.Invoke(DescribeError(item));
                return false;
            }
            if (item.HCop == hCop && IsTerminalStatus(item) && stopwatch.Elapsed <= budget)
            {
                _trace?.Invoke($"CoP=0x{hCop:X8} terminalstatus=0x{item.Status:X8} efter avbrott.");
                return true;
            }
        }
        return false;
    }

    private static bool IsTerminalStatus(PduEvent item) =>
        item.ItemType == PduConstants.ItemTypeStatus &&
        item.Status is PduConstants.CoPStatusFinished or PduConstants.CoPStatusCancelled;

    private static bool MatchesRequest(byte[] request, byte[] response)
    {
        if (ObdIIMode.IsDtcRead(request[0]))
        {
            return (response is [0x7F, var service, _] && service == request[0]) ||
                ObdResponseParser.MatchesCanDtcResponse(request[0], response);
        }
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

    private static ExchangeResult NativeFailure(PduEvent item) =>
        ExchangeResult.Failed(item.ErrorCode == PduConstants.EventReceiveTimeout
            ? DiagnosticReadFailure.Timeout : DiagnosticReadFailure.TransportError, DescribeError(item));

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
        if (errors.Count > 0)
        {
            _cleanupError = string.Join(" ", errors);
        }
        return _cleanupError;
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
