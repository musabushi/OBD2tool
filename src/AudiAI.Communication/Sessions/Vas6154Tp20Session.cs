using System.Diagnostics;
using AudiAI.Communication.Pdu;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using static AudiAI.Communication.Pdu.PduConstants;

namespace AudiAI.Communication.Sessions;

/// <summary>Owns one explicit, qualified VW TP2.0 channel and its read-only identification.</summary>
internal sealed class Vas6154Tp20Session(
    ITp20PduApi api, Action<string>? trace = null, bool ownsApi = true, Action? releaseLease = null,
    TimeSpan? readTimeout = null, uint? requiredResourceId = null, TimeSpan? cleanupTimeout = null)
    : IKwpIdentificationSession
{
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(8);
    internal static readonly TimeSpan DefaultCleanupTimeout = TimeSpan.FromSeconds(2);
    // Phase 5B verified this runtime ID on the qualified VW OS 34.0.0 installation.
    internal const uint QualifiedEcu01ResourceId = 0x30030005;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(5);
    private static readonly TimeSpan CancelObservation = TimeSpan.FromMilliseconds(250);
    private readonly TimeSpan _cleanupTimeout = cleanupTimeout ?? DefaultCleanupTimeout;
    private const byte EngineAddress = 1;
    private const uint Urid = 1;
    private const uint CommunicationStarted = 0x8052;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private uint _module;
    private uint _link;
    private uint _resource;
    private volatile bool _open;
    private bool _disposed;
    private bool _readStarted;
    private bool _constructed;
    private bool _moduleConnected;
    private bool _cllCreated;
    private bool _connected;
    private bool _communicationStarted;
    private bool _cleanupComplete;
    private string? _cleanupFailure;
    private string? _expectedLossMessage;

    public Guid Id { get; } = Guid.NewGuid();
    public string InterfaceName => "VAS 6154A USB · VW TP2.0";
    public bool IsOpen => _open;
    public bool IsSimulated => false;

    public async Task<OperationResult> OpenAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await RunOpenAsync(Stopwatch.StartNew(), DefaultTimeout, cancellationToken).ConfigureAwait(false);
            return OperationResult.Ok("VW TP2.0-kanalen är öppen. ECU-identifikation har inte verifierats.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return OperationResult.Failed(WithCleanup(ex.Message));
        }
    }

    private async Task RunOpenAsync(Stopwatch clock, TimeSpan budget, CancellationToken token)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (IsOpen)
            {
                return;
            }

            try
            {
                await Task.Run(() => OpenChannelAsync(clock, budget, token), CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch
            {
                await Task.Run(Cleanup, CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task OpenChannelAsync(Stopwatch clock, TimeSpan budget, CancellationToken token)
    {
        if (_cleanupFailure is not null)
        {
            throw new IOException(_cleanupFailure);
        }

        CheckBudget(clock, budget, token);
        Check("PDUConstruct", api.Construct());
        _constructed = true;
        CheckBudget(clock, budget, token);
        var modules = Require("PDUGetModuleIds", api.GetModules());
        var candidates = modules.Where(module => module.ModuleTypeId == Vas6154ModuleTypeId ||
            module.Name.Contains("6154", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (candidates is not [var vas] || vas.ModuleTypeId != Vas6154ModuleTypeId ||
            vas.HMod is HandleUndefined or IdUndefined || vas.Status != ModuleStatusAvailable)
        {
            throw new InvalidOperationException("En entydig, ledig VAS 6154A krävs.");
        }

        _module = vas.HMod;
        Log($"VAS-modul typ=0x{vas.ModuleTypeId:X} status=0x{vas.Status:X8}");
        CheckBudget(clock, budget, token);
        Check("PDUModuleConnect", api.ModuleConnect(_module));
        _moduleConnected = true;
        CheckBudget(clock, budget, token);
        RequireStatus(HandleUndefined, ModuleStatusReady);
        CheckBudget(clock, budget, token);

        var route = PduResourceProfile.VwTp20.FindSingle(api, _module, token, Log);
        if (!route.Success)
        {
            throw new IOException(route.Message);
        }

        var resource = route.Value!;
        if (resource.ProtocolId != 100)
        {
            throw new NotSupportedException("Okänd VW TP 2.0-profil.");
        }
        if (requiredResourceId is { } expected && resource.ResourceId != expected)
        {
            throw new NotSupportedException(
                $"TP 2.0-provet kräver resurs 0x{expected:X8}. API:t rapporterade 0x{resource.ResourceId:X8}.");
        }

        _resource = resource.ResourceId;
        CheckBudget(clock, budget, token);
        Check("PDUCreateComLogicalLink", api.CreateComLogicalLink(_module, resource.BusTypeId,
            resource.ProtocolId, resource.Pins, _resource, out _link), $" resurs=0x{_resource:X8}");
        _cllCreated = true;
        ConfigureAddress(clock, budget, token);
        CheckBudget(clock, budget, token);
        Check("PDUConnect", api.Connect(_module, _link));
        _connected = true;
        CheckBudget(clock, budget, token);

        var elapsed = Stopwatch.StartNew();
        var status = api.StartChannelCommunication(_module, _link, out var start);
        Check("PDUStartComPrimitive(STARTCOMM)", status, $" CoP=0x{start:X8}");
        await WaitForPrimitiveAsync(start, false, clock, budget, elapsed, token).ConfigureAwait(false);
        RequireStatus(_link, CommunicationStarted);
        _communicationStarted = true;
        CheckBudget(clock, budget, token);
        _readStarted = false;
        _open = true;
    }

    private void ConfigureAddress(Stopwatch clock, TimeSpan budget, CancellationToken token)
    {
        foreach (var (name, expected) in new (string, uint)[] { ("DestAddr", EngineAddress), ("TesterAddr", 0) })
        {
            var id = ResolveParam(name, clock, budget, token);
            CheckBudget(clock, budget, token);
            Check($"PDUGetComParam({name})", api.ReadInitValue(_module, _link, id, out var value), $" värde=0x{value:X}");
            if (value != expected)
            {
                throw new InvalidDataException($"Fel TP-adress i {name}.");
            }
        }

        CheckBudget(clock, budget, token);
        var table = Require("PDUGetUniqueRespIdTable", api.GetUniqueResponseTemplate(_module, _link));
        var values = table.ToDictionary(parameter => parameter.Id, parameter => parameter.Value);
        foreach (var (name, expected) in new (string, uint)[] {
            ("PhysIdFormat", 0), ("PhysReqIdSetup", 0x200), ("PhysRespIdSetup", 0x201),
            ("PhysReqIdCon", 0x740), ("PhysRespIdCon", 0x300) })
        {
            var id = ResolveParam(name, clock, budget, token);
            if (!values.TryGetValue(id, out var value) || value != expected)
            {
                throw new InvalidDataException($"Obekräftad TP 2.0-rutt i {name}.");
            }
        }

        CheckBudget(clock, budget, token);
        Check("PDUSetUniqueRespIdTable", api.SetUniqueResponse(_module, _link, Urid, table), $" URID={Urid}");
    }

    private uint ResolveParam(string name, Stopwatch clock, TimeSpan budget, CancellationToken token)
    {
        CheckBudget(clock, budget, token);
        Check($"PDUGetObjectId(CPM_VWTP_{name})", api.GetObjectId(ObjectTypeComParam, "CPM_VWTP_" + name, out var id));
        if (id is IdUndefined or HandleUndefined)
        {
            throw new NotSupportedException(name);
        }
        return id;
    }

    private void RequireStatus(uint link, uint expected)
    {
        var step = link == HandleUndefined ? "PDUGetStatus(module)" : "PDUGetStatus(CLL)";
        Check(step, api.GetStatus(_module, link, HandleUndefined, out var state, out var extra),
            $" status=0x{state:X8} extra=0x{extra:X8}");
        if (state != expected)
        {
            throw new IOException($"{step}: oväntad status 0x{state:X8}, extra 0x{extra:X8}.");
        }
    }

    public async Task<KwpIdentificationResult> ReadIdentificationAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var (data, evidence) = await RunReadAsync(Stopwatch.StartNew(), readTimeout ?? DefaultTimeout, cancellationToken)
                .ConfigureAwait(false);
            return KwpIdentificationParser.Parse(data, evidence);
        }
        catch (KwpExchangeException ex)
        {
            return new(ex.Failure, WithCleanup(ex.Message), NativeCode: ex.Code, NegativeResponseCode: ex.Nrc);
        }
        catch (OperationCanceledException)
        {
            return new(DiagnosticReadFailure.Cancelled, WithCleanup("Identifieringsläsningen avbröts."));
        }
        catch (TimeoutException ex)
        {
            return new(DiagnosticReadFailure.Timeout, WithCleanup(ex.Message));
        }
        catch (Exception ex)
        {
            return new(DiagnosticReadFailure.TransportError, WithCleanup(ex.Message));
        }
    }

    internal async Task<KwpIdentification> RunProbeAsync(TimeSpan budget, CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            await RunOpenAsync(clock, budget, token).ConfigureAwait(false);
            var (data, _) = await RunReadAsync(clock, budget, token).ConfigureAwait(false);
            return new(EngineAddress, data.AsMemory(2));
        }
        catch (KwpExchangeException ex)
        {
            throw new IOException(ex.Message, ex);
        }
    }

    private async Task<(byte[] Data, KwpResponseEvidence Evidence)> RunReadAsync(
        Stopwatch clock, TimeSpan budget, CancellationToken token)
    {
        if (!await _gate.WaitAsync(budget, token).ConfigureAwait(false))
        {
            throw new TimeoutException("TP 2.0-länken är upptagen.");
        }
        try
        {
            if (!IsOpen || _readStarted)
            {
                throw new KwpExchangeException(DiagnosticReadFailure.Unsupported,
                    "En ny kvalificerad TP 2.0-session krävs för identifieringsläsningen.");
            }

            try
            {
                return await Task.Run(async () =>
                {
                    CheckBudget(clock, budget, token);
                    _readStarted = true;
                    var elapsed = Stopwatch.StartNew();
                    Check("PDUStartComPrimitive(SENDRECV, 1A 9B)",
                        api.StartSendReceive(_module, _link, [0x1A, 0x9B], Urid, out var cop),
                        $" CoP=0x{cop:X8} URID={Urid}");
                    var (data, evidence) = await WaitForPrimitiveAsync(cop, true, clock, budget, elapsed, token)
                        .ConfigureAwait(false);
                    return (data!, evidence!);
                }, CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                await Task.Run(Cleanup, CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<(byte[]? Data, KwpResponseEvidence? Evidence)> WaitForPrimitiveAsync(
        uint cop, bool read, Stopwatch clock, TimeSpan budget, Stopwatch elapsed, CancellationToken token)
    {
        if (cop is HandleUndefined or IdUndefined)
        {
            throw new IOException("D-PDU returnerade inget giltigt CoP-handtag.");
        }

        var terminal = false;
        byte[]? reply = null;
        KwpResponseEvidence? evidence = null;
        KwpExchangeException? rejection = null;
        try
        {
            while (true)
            {
                CheckBudget(clock, budget, token);
                var result = api.GetEventItem(_module, _link, out var item);
                if (result == ErrEventQueueEmpty)
                {
                    var remaining = budget - clock.Elapsed;
                    if (remaining > TimeSpan.Zero)
                    {
                        await Task.Delay(remaining < PollInterval ? remaining : PollInterval, token).ConfigureAwait(false);
                    }
                    continue;
                }

                Check("PDUGetEventItem", result);
                if (item.HCop == HandleUndefined && item.ItemType == ItemTypeError)
                {
                    throw NativeEventError(item);
                }
                if (item.HCop != cop)
                {
                    continue;
                }

                terminal = IsTerminal(item);
                Log($"CoP=0x{cop:X8} typ=0x{item.ItemType:X4} status=0x{item.Status:X8} " +
                    $"URID={item.UniqueResponseIdentifier} byte={item.Data.Length} tid={elapsed.Elapsed.TotalMilliseconds:F2} ms");
                CheckBudget(clock, budget, token);
                if (terminal)
                {
                    if (rejection is not null)
                    {
                        throw rejection;
                    }
                    if (item.Status == CoPStatusCancelled)
                    {
                        throw new KwpExchangeException(DiagnosticReadFailure.Cancelled, "D-PDU avbröt primitivet.");
                    }
                    if (read && reply is null)
                    {
                        throw new KwpExchangeException(DiagnosticReadFailure.NoResponse, "Inget slutligt KWP-svar.");
                    }
                    return (reply, evidence);
                }
                if (item.ItemType == ItemTypeError)
                {
                    rejection ??= NativeEventError(item);
                }
                else if (read && item.ItemType == ItemTypeResult)
                {
                    if (item.UniqueResponseIdentifier != Urid || reply is not null)
                    {
                        rejection ??= new(DiagnosticReadFailure.InvalidResponse, "Tvetydig KWP-svarskälla.");
                    }
                    else if (item.Data is [0x7F, 0x1A, var nrc])
                    {
                        if (nrc != 0x78)
                        {
                            rejection ??= new(DiagnosticReadFailure.NegativeResponse, $"KWP NRC 0x{nrc:X2}", nrc: nrc);
                        }
                    }
                    else if (item.Data is [0x5A, 0x9B, _, ..])
                    {
                        reply = item.Data;
                        evidence = new("VW TP2.0", EngineAddress, _resource, cop, Urid, elapsed.Elapsed,
                            DateTimeOffset.UtcNow);
                    }
                    else
                    {
                        rejection ??= new(DiagnosticReadFailure.InvalidResponse, "Ogiltigt KWP-identifieringssvar.");
                    }
                }
            }
        }
        catch (TimeoutException) when (rejection is not null)
        {
            throw rejection;
        }
        finally
        {
            if (!terminal)
            {
                await CancelAndObserveAsync(cop).ConfigureAwait(false);
            }
        }
    }

    private async Task CancelAndObserveAsync(uint cop)
    {
        try
        {
            var code = api.CancelComPrimitive(_module, _link, cop);
            Log($"PDUCancelComPrimitive=0x{code:X8} CoP=0x{cop:X8}");
            if (code is StatusNoError or ErrInvalidHandle)
            {
                // Polling is bounded between calls. A blocked VW DLL call cannot be interrupted here.
                var clock = Stopwatch.StartNew();
                while (clock.Elapsed < CancelObservation)
                {
                    var result = api.GetEventItem(_module, _link, out var item);
                    if (result == ErrEventQueueEmpty)
                    {
                        await Task.Delay(PollInterval).ConfigureAwait(false);
                    }
                    else if (result != StatusNoError)
                    {
                        Log($"PDUGetEventItem efter avbrott=0x{result:X8}");
                        break;
                    }
                    else if (item.HCop == cop && IsTerminal(item) && clock.Elapsed <= CancelObservation)
                    {
                        Log($"CoP=0x{cop:X8} terminalstatus=0x{item.Status:X8} efter avbrott.");
                        return;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log($"CoP-avbrott misslyckades: {ex.Message}");
        }

        Log($"CoP=0x{cop:X8} saknar bekräftad terminalstatus. Länken tas ur bruk.");
    }

    private static bool IsTerminal(PduEvent item) =>
        item.ItemType == ItemTypeStatus && item.Status is CoPStatusFinished or CoPStatusCancelled;

    private static void CheckBudget(Stopwatch clock, TimeSpan budget, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (clock.Elapsed >= budget)
        {
            throw new TimeoutException("Tidsgräns för TP 2.0 överskriden.");
        }
    }

    private static KwpExchangeException NativeEventError(PduEvent item) =>
        new(item.ErrorCode == EventReceiveTimeout ? DiagnosticReadFailure.Timeout : DiagnosticReadFailure.TransportError,
            $"TP 2.0-fel 0x{item.ErrorCode:X8}, extra 0x{item.ExtraErrorInfo:X8}.", item.ErrorCode);

    private void Check(string step, uint code, string detail = "")
    {
        Log($"{step}=0x{code:X8}{detail}");
        if (code != StatusNoError)
        {
            throw new KwpExchangeException(DiagnosticReadFailure.TransportError, $"{step} 0x{code:X8}{detail}.", code);
        }
    }

    private T Require<T>(string step, OperationResult<T> result)
    {
        if (!result.Success || result.Value is null)
        {
            throw new IOException(result.Message);
        }
        Log($"{step}=0x00000000");
        return result.Value;
    }

    private void Log(string message)
    {
        try
        {
            trace?.Invoke(message);
        }
        catch
        {
            // A failing trace sink cannot change ownership of a completed native operation.
        }
    }

    private void Cleanup()
    {
        if (_cleanupComplete)
        {
            return;
        }
        _cleanupComplete = true;
        _open = false;

        var expectedLossMessages = new List<string>();
        var unexpectedErrors = new List<string>();

        // STOPCOMM before disconnect if communication was started and still appears viable
        if (_communicationStarted)
        {
            // Refresh native status before deciding
            var moduleStatusCode = api.GetStatus(_module, HandleUndefined, HandleUndefined, out var moduleState, out var moduleExtra);
            var cllStatusCode = api.GetStatus(_module, _link, HandleUndefined, out var cllState, out var cllExtra);
            Log($"PDUGetStatus(module)=0x{moduleStatusCode:X8} status=0x{moduleState:X8} extra=0x{moduleExtra:X8}");
            Log($"PDUGetStatus(CLL)=0x{cllStatusCode:X8} status=0x{cllState:X8} extra=0x{cllExtra:X8}");

            // Module gone: status query returns ErrCommPcToVciFailed OR module state is NotAvailable
            bool moduleGone = moduleStatusCode == ErrCommPcToVciFailed
                || moduleState == ModuleStatusNotAvailable;

            // CLL handle invalid: status query returns ErrInvalidHandle
            bool cllHandleInvalid = cllStatusCode == ErrInvalidHandle;

            // CLL offline: status query succeeds but state is Offline
            bool cllOffline = cllStatusCode == StatusNoError && cllState == CllStatusOffline;

            if (moduleGone)
            {
                // Module gone: expected loss, skip STOPCOMM, skip Disconnect, skip Destroy
                var msg = moduleStatusCode == ErrCommPcToVciFailed
                    ? "module status query 0x00000011"
                    : $"module status 0x{moduleState:X8}";
                expectedLossMessages.Add(msg);
                _connected = false;
                _cllCreated = false;
            }
            else if (cllHandleInvalid)
            {
                // Stale/invalid CLL handle: programming error, skip STOPCOMM, skip Disconnect, skip Destroy
                unexpectedErrors.Add($"CLL status query 0x{cllStatusCode:X8}");
                _connected = false;
                _cllCreated = false;
            }
            else if (cllOffline)
            {
                // CLL offline but handle valid: expected loss, skip STOPCOMM, skip Disconnect, DO Destroy
                expectedLossMessages.Add($"CLL status 0x{cllState:X8}");
                _connected = false;
                // Keep _cllCreated = true so we still call DestroyComLogicalLink
            }
            else
            {
                // Issue STOPCOMM with bounded wait
                var stopStatus = api.StopChannelCommunication(_module, _link, out var stopCop);
                Log($"PDUStartComPrimitive(STOPCOMM)=0x{stopStatus:X8} CoP=0x{stopCop:X8}");
                if (stopStatus == StatusNoError)
                {
                    var clock = Stopwatch.StartNew();
                    while (clock.Elapsed < _cleanupTimeout)
                    {
                        var result = api.GetEventItem(_module, _link, out var item);
                        if (result == ErrEventQueueEmpty)
                        {
                            Task.Delay(PollInterval).Wait();
                            continue;
                        }
                        if (result != StatusNoError)
                        {
                            Log($"PDUGetEventItem STOPCOMM=0x{result:X8}");
                            break;
                        }
                        if (item.HCop == stopCop && item.ItemType == ItemTypeStatus)
                        {
                            Log($"STOPCOMM CoP=0x{stopCop:X8} status=0x{item.Status:X8}");
                            if (item.Status is CoPStatusFinished or CoPStatusCancelled)
                            {
                                if (item.Status == CoPStatusCancelled)
                                {
                                    unexpectedErrors.Add($"STOPCOMM cancelled 0x{item.Status:X8}");
                                }
                                break;
                            }
                        }
                    }
                    if (clock.Elapsed >= _cleanupTimeout)
                    {
                        unexpectedErrors.Add("STOPCOMM timeout");
                    }
                }
                else if (stopStatus == ErrCommPcToVciFailed)
                {
                    // Communication lost during STOPCOMM: expected loss, skip Disconnect, skip Destroy
                    expectedLossMessages.Add($"STOPCOMM 0x{stopStatus:X8}");
                    _connected = false;
                    _cllCreated = false;
                }
                else if (stopStatus == ErrCllNotConnected)
                {
                    // Not connected: expected loss, skip Disconnect, DO Destroy
                    expectedLossMessages.Add($"STOPCOMM 0x{stopStatus:X8}");
                    _connected = false;
                    // Keep _cllCreated = true
                }
                else
                {
                    // Other STOPCOMM error: unexpected
                    unexpectedErrors.Add($"STOPCOMM 0x{stopStatus:X8}");
                }
            }
        }

        // Disconnect
        if (_connected)
        {
            var code = api.Disconnect(_module, _link);
            Log($"PDUDisconnect=0x{code:X8}");
            if (code != StatusNoError)
            {
                if (code == ErrCommPcToVciFailed)
                {
                    // Communication lost: expected loss, skip Destroy
                    expectedLossMessages.Add($"PDUDisconnect 0x{code:X8}");
                    _cllCreated = false;
                }
                else
                {
                    // Other disconnect error: unexpected
                    unexpectedErrors.Add($"PDUDisconnect 0x{code:X8}");
                }
            }
        }

        // Destroy CLL
        if (_cllCreated)
        {
            var code = api.DestroyComLogicalLink(_module, _link);
            Log($"PDUDestroyComLogicalLink=0x{code:X8}");
            if (code != StatusNoError)
            {
                unexpectedErrors.Add($"PDUDestroyComLogicalLink 0x{code:X8}");
            }
        }

        // Module disconnect
        if (_moduleConnected)
        {
            var code = api.ModuleDisconnect(_module);
            Log($"PDUModuleDisconnect=0x{code:X8}");
            if (code != StatusNoError)
            {
                unexpectedErrors.Add($"PDUModuleDisconnect 0x{code:X8}");
            }
        }

        // Destruct
        if (_constructed)
        {
            var code = api.Destruct();
            Log($"PDUDestruct=0x{code:X8}");
            if (code != StatusNoError)
            {
                unexpectedErrors.Add($"PDUDestruct 0x{code:X8}");
            }
        }

        if (expectedLossMessages.Count > 0)
        {
            _expectedLossMessage = string.Join(" ", expectedLossMessages);
        }
        if (unexpectedErrors.Count > 0)
        {
            _cleanupFailure = string.Join(" ", unexpectedErrors);
        }
    }

    private string WithCleanup(string primary)
    {
        var cleanup = _cleanupFailure ?? _expectedLossMessage;
        return cleanup is null ? primary : $"{primary} Städning: {cleanup}";
    }

    public async Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(Cleanup, CancellationToken.None).ConfigureAwait(false);
            // Expected loss (communication loss, offline) returns Success with message
            // Unexpected errors return Failed
            if (_cleanupFailure is not null)
            {
                return OperationResult.Failed(_expectedLossMessage is null
                    ? _cleanupFailure
                    : $"{_expectedLossMessage} {_cleanupFailure}");
            }
            return _expectedLossMessage is null
                ? OperationResult.Ok()
                : OperationResult.Ok(_expectedLossMessage);
        }
        finally
        {
            _gate.Release();
        }
    }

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
            try
            {
                await Task.Run(Cleanup, CancellationToken.None).ConfigureAwait(false);
                if (ownsApi)
                {
                    api.Dispose();
                }
            }
            finally
            {
                releaseLease?.Invoke();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<ObdIIResult> SendObdRequestAsync(ObdIIRequest request, TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ObdIIResult.NotSupported("Den här TP 2.0-rutten stöder endast KWP-identifikation."));

    public Task<UdsResult> SendUdsRequestAsync(int canId, byte[] payload, TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UdsResult.Failed("Den här TP 2.0-rutten stöder endast KWP-identifikation."));

    public Task<int?> ReadBatteryMillivoltsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<int?>(null);

    private sealed class KwpExchangeException(
        DiagnosticReadFailure failure, string message, uint? code = null, byte? nrc = null) : IOException(message)
    {
        internal DiagnosticReadFailure Failure { get; } = failure;
        internal uint? Code { get; } = code;
        internal byte? Nrc { get; } = nrc;
    }
}