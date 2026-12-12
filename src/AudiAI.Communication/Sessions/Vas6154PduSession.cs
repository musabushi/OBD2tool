using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    private const int ResponseCanIdOffset = 8;

    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(5);

    private readonly IPduApi _api;
    private readonly Action<string>? _trace;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private uint _hMod;
    private uint _hCll;
    private uint _requestComParamId;
    private uint _responseComParamId;
    private bool _constructed;
    private bool _moduleConnected;
    private bool _cllCreated;
    private bool _connected;
    private bool _disposed;

    internal Vas6154PduSession(IPduApi api, Action<string>? trace = null)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _trace = trace;
    }

    public Guid Id { get; } = Guid.NewGuid();

    public string InterfaceName => "VAS 6154";

    public bool IsOpen => !_disposed && _connected;

    /// <summary>
    /// True once <c>PDUModuleConnect</c> has succeeded. The session manager uses this to avoid
    /// masking a real D-PDU failure with a fallback to another transport.
    /// </summary>
    public bool ModuleConnected { get; private set; }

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

            // A previous failed attempt may have left native state behind; release it first.
            Cleanup();

            var result = OpenCore();
            if (!result.Success)
            {
                Cleanup();
            }

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    private OperationResult OpenCore()
    {
        // Tracks whether this attempt reached PDUModuleConnect; the manager uses it after a
        // failure to decide whether a different transport could possibly help.
        ModuleConnected = false;

        var result = _api.Construct();
        Trace("PDUConstruct", result);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult.Failed($"PDUConstruct misslyckades (0x{result:X8}).");
        }

        _constructed = true;

        var modules = _api.GetModules();
        if (!modules.Success)
        {
            _trace?.Invoke($"PDUGetModuleIds=misslyckades ({modules.Message})");
            return OperationResult.Failed(modules.Message);
        }

        _trace?.Invoke(
            $"PDUGetModuleIds=0x{PduConstants.StatusNoError:X8} moduler={modules.Value!.Count}");

        var module = ChooseVasModule(modules.Value!);
        if (module is null)
        {
            return OperationResult.Failed(
                "Ingen VAS 6154 hittades via D-PDU API. Anslut kabeln och försök igen.");
        }

        _trace?.Invoke(
            $"VAS-modul: '{module.Value.Name}' hMod=0x{module.Value.HMod:X8} " +
            $"status=0x{module.Value.Status:X8}");

        if (module.Value.Status != PduConstants.ModuleStatusAvailable)
        {
            return OperationResult.Failed(
                $"VAS 6154 hittades men är inte tillgänglig (status 0x{module.Value.Status:X8}).");
        }

        _hMod = module.Value.HMod;

        result = _api.ModuleConnect(_hMod);
        Trace("PDUModuleConnect", result);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult.Failed(
                $"PDUModuleConnect misslyckades (0x{result:X8}). {DescribeLastError()}");
        }

        _moduleConnected = true;
        ModuleConnected = true;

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

        _moduleConnected = true;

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
        _requestComParamId = requestId;
        _responseComParamId = responseId;

        // Sane defaults for the powertrain bus; per-request ids are applied as temporary params.
        result = SetCanIds((int)PduConstants.ObdRequestCanId);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult.Failed(
                $"PDUSetComParam (CAN-id) misslyckades (0x{result:X8}). {DescribeLastError()}");
        }

        result = _api.Connect(_hMod, _hCll);
        Trace("PDUConnect", result);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult.Failed(
                $"PDUConnect misslyckades (0x{result:X8}). {DescribeLastError()}");
        }

        _connected = true;
        return OperationResult.Ok();
    }

    private static PduModuleInfo? ChooseVasModule(IReadOnlyList<PduModuleInfo> modules)
    {
        PduModuleInfo? fallback = null;
        foreach (var module in modules)
        {
            var isVas6154 = module.ModuleTypeId == PduConstants.Vas6154ModuleTypeId
                || module.Name.Contains("VAS6154", StringComparison.OrdinalIgnoreCase);
            if (!isVas6154)
            {
                continue;
            }

            if (module.Status == PduConstants.ModuleStatusAvailable)
            {
                return module;
            }

            fallback ??= module;
        }

        return fallback;
    }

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

    private uint SetCanIds(int canId)
    {
        var result = _api.SetComParam(
            _hMod,
            _hCll,
            _requestComParamId,
            PduConstants.ComParamTypeUnum32,
            PduConstants.ComParamClassUniqueId,
            (uint)canId);
        _trace?.Invoke(
            $"PDUSetComParam(CP_CanPhysReqId)=0x{result:X8} value=0x{canId:X3}");
        if (result != PduConstants.StatusNoError && result != PduConstants.ErrComParamNotSupported)
        {
            return result;
        }

        result = _api.SetComParam(
            _hMod,
            _hCll,
            _responseComParamId,
            PduConstants.ComParamTypeUnum32,
            PduConstants.ComParamClassUniqueId,
            (uint)(canId + ResponseCanIdOffset));
        _trace?.Invoke(
            $"PDUSetComParam(CP_CanRespUSDTId)=0x{result:X8} " +
            $"value=0x{canId + ResponseCanIdOffset:X3}");
        if (result == PduConstants.ErrComParamNotSupported)
        {
            return PduConstants.StatusNoError;
        }
        return result;
    }

    private void Trace(string step, uint result) =>
        _trace?.Invoke($"{step}=0x{result:X8}");

    private string DescribeLastError()
    {
        var result = _api.GetLastError(
            _hMod,
            PduConstants.HandleUndefined,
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
            Cleanup();
            return OperationResult.Ok();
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

        var payload = new byte[2 + request.Data.Count];
        payload[0] = request.Mode;
        payload[1] = request.Pid;
        for (var index = 0; index < request.Data.Count; index++)
        {
            payload[2 + index] = request.Data[index];
        }

        var message = await SendAndReceiveAsync(
            (int)PduConstants.ObdRequestCanId,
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

        if (!UdsProtocol.IsReadOnlyRequest(payload))
        {
            return UdsResult.Failed(
                "Endast läsning stöds: 0x22 (ReadDataByIdentifier) och 0x19 0x02 " +
                "(ReadDtcByStatusMask). Förfrågan avvisades lokalt och skickades inte.");
        }

        if (canId <= 0 || canId + ResponseCanIdOffset > 0x7FF)
        {
            return UdsResult.Failed(
                $"Stöds ej: CAN-id 0x{canId:X3} ligger utanför 11-bitarsområdet.");
        }

        var message = await SendAndReceiveAsync(canId, payload, timeout, cancellationToken)
            .ConfigureAwait(false);
        if (!message.Success)
        {
            return UdsResult.Failed(message.Message);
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
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!IsOpen)
            {
                return OperationResult<byte[]>.Failed("Ingen öppen session.");
            }

            // The default powertrain ids are already active (set before PDUConnect). Only a
            // different ECU needs temporary ComParams, which the API scopes to this one
            // ComPrimitive and restores to the active buffer when it returns.
            var useWorkingBuffer = canId != (int)PduConstants.ObdRequestCanId;
            if (useWorkingBuffer)
            {
                var setIdResult = SetCanIds(canId);
                if (setIdResult != PduConstants.StatusNoError)
                {
                    return OperationResult<byte[]>.Failed(
                        $"Kunde inte ställa in CAN-id 0x{canId:X3} (0x{setIdResult:X8}).");
                }
            }

            var startResult = _api.StartSendReceive(_hMod, _hCll, payload, useWorkingBuffer, out var hCop);
            if (startResult != PduConstants.StatusNoError)
            {
                return OperationResult<byte[]>.Failed(
                    $"Kunde inte skicka förfrågan via D-PDU API (0x{startResult:X8}).");
            }

            return await WaitForResponseAsync(hCop, timeout ?? DefaultTimeout, cancellationToken)
                .ConfigureAwait(false);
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
            _gate.Release();
        }
    }

    private async Task<OperationResult<byte[]>> WaitForResponseAsync(
        uint hCop,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var finished = false;
        try
        {
            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed < timeout)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var result = _api.GetEventItem(_hMod, _hCll, out var item);
                if (result != PduConstants.StatusNoError)
                {
                    await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (item.HCop != hCop)
                {
                    continue;
                }

                switch (item.ItemType)
                {
                    case PduConstants.ItemTypeResult:
                        finished = true;
                        return item.Data.Length == 0
                            ? OperationResult<byte[]>.Failed("ECU svarade utan data.")
                            : OperationResult<byte[]>.Ok(item.Data);

                    case PduConstants.ItemTypeError:
                        finished = true;
                        return OperationResult<byte[]>.Failed(DescribeError(item));

                    case PduConstants.ItemTypeStatus when item.Status is
                        PduConstants.CoPStatusFinished or PduConstants.CoPStatusCancelled:
                        finished = true;
                        return OperationResult<byte[]>.Failed(
                            item.Status == PduConstants.CoPStatusCancelled
                                ? "Förfrågan avbröts."
                                : "Inget svar från ECU (kommunikationen avslutades).");
                }
            }

            return OperationResult<byte[]>.Failed("Tidsgräns överskriden: inget svar från ECU.");
        }
        finally
        {
            if (!finished)
            {
                _api.CancelComPrimitive(_hMod, _hCll, hCop);
            }
        }
    }

    private static string DescribeError(PduEvent item) =>
        $"ECU/gränssnitt rapporterade ett fel (0x{item.ErrorCode:X8}, extra 0x{item.ExtraErrorInfo:X8}).";

    /// <summary>Releases native resources in the reverse order of acquisition.</summary>
    private void Cleanup()
    {
        if (_connected)
        {
            _api.Disconnect(_hMod, _hCll);
            _connected = false;
        }

        if (_cllCreated)
        {
            _api.DestroyComLogicalLink(_hMod, _hCll);
            _cllCreated = false;
        }

        if (_moduleConnected)
        {
            _api.ModuleDisconnect(_hMod);
            _moduleConnected = false;
        }

        if (_constructed)
        {
            _api.Destruct();
            _constructed = false;
        }

        _hMod = 0;
        _hCll = 0;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            Cleanup();
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
            _api.Dispose();
        }
    }
}
