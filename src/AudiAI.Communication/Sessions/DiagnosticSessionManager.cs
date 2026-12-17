using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Pdu;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Usb;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.Sessions;

/// <summary>
/// Manages one diagnostic session per discovered interface. J2534 and VAS sessions
/// are fully separate: a session is bound to exactly one interface and the two
/// technologies are never mixed in a single session.
/// </summary>
public sealed class DiagnosticSessionManager : IDiagnosticSessionManager, IDisposable, IAsyncDisposable
{
    private readonly IInterfaceDiscoveryService _discovery;
    private readonly string _j2534HostExePath;
    private readonly Func<string, string?, BridgeClient> _j2534ClientFactory;
    private readonly string _vasHost;
    private readonly int _vasPort;
    private readonly Func<IPduApi?>? _pduApiFactory;
    private readonly Action<string>? _pduLog;
    private readonly Func<IPduApi?>? _tp20ApiFactory;
    private readonly ObdQualificationMode _obdQualification;
    private readonly ObdQualificationScenario _obdScenario;
    private readonly ConcurrentDictionary<string, IDiagnosticSession> _sessions = new();
    private readonly ConcurrentDictionary<string, ObdRequestBoundary> _obdBoundaries = new();
    private readonly SemaphoreSlim _sessionGate = new(1, 1);
    private bool _disposed;

    public DiagnosticSessionManager(
        IInterfaceDiscoveryService discovery,
        string j2534HostExePath,
        Func<string, string?, BridgeClient> j2534ClientFactory,
        string vasHost = "192.168.13.69",
        int vasPort = 13400,
        Func<IPduApi?>? pduApiFactory = null,
        Action<string>? pduLog = null,
        Func<IPduApi?>? tp20ApiFactory = null,
        ObdQualificationMode obdQualification = ObdQualificationMode.None,
        ObdQualificationScenario obdScenario = ObdQualificationScenario.None)
    {
        if (obdQualification == ObdQualificationMode.None)
        {
            if (obdScenario != ObdQualificationScenario.None)
            {
                throw new NotSupportedException(
                    "En scenarieidentifierare kräver en aktiv OBD-II-kvalificeringstransport.");
            }
        }
        else if (!ObdQualificationPolicy.IsScenarioValidForMode(obdScenario, obdQualification))
        {
            throw new NotSupportedException(
                $"OBD-II-kvalificering ({obdQualification}) kräver en giltig scenarieidentifierare: " +
                "HW04-HW09 för VAS och HW10-HW12 för J2534.");
        }

        _discovery = discovery ?? throw new ArgumentNullException(nameof(discovery));
        _j2534HostExePath = j2534HostExePath ?? throw new ArgumentNullException(nameof(j2534HostExePath));
        _j2534ClientFactory = j2534ClientFactory ?? throw new ArgumentNullException(nameof(j2534ClientFactory));
        _vasHost = vasHost ?? throw new ArgumentNullException(nameof(vasHost));
        _vasPort = vasPort;
        _pduApiFactory = pduApiFactory;
        _pduLog = pduLog;
        _tp20ApiFactory = tp20ApiFactory;
        _obdQualification = obdQualification;
        _obdScenario = obdScenario;
    }

    public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces(
        CancellationToken ct = default) =>
        _discovery.DiscoverAsync(ct);

    public async Task<IKwpIdentificationSession> OpenQualifiedTp20Session(
        string interfaceId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(interfaceId);
        await _sessionGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (await GetExistingSessionAsync(interfaceId).ConfigureAwait(false) is not null)
            {
                throw new InvalidOperationException("Stäng den öppna sessionen innan en ny TP 2.0-kanal startas.");
            }

            var interfaces = await GetAvailableInterfaces(ct).ConfigureAwait(false);
            var selected = interfaces.Where(d => d.Id == interfaceId).ToArray();
            if (selected is not [{ Technology: "VAS 6154", HasUnambiguousVasUsbDevice: true }])
            {
                throw new NotSupportedException("En entydig VAS 6154A över USB krävs för TP 2.0.");
            }

            ct.ThrowIfCancellationRequested();
            Vas6154Tp20Session session;
            if (_tp20ApiFactory is not null)
            {
                var api = _tp20ApiFactory();
                if (api is not ITp20PduApi tp20)
                {
                    api?.Dispose();
                    throw new NotSupportedException("VW TP 2.0 saknas.");
                }
                session = new(tp20, _pduLog, requiredResourceId: Vas6154Tp20Session.QualifiedEcu01ResourceId);
            }
            else
            {
                session = VwTp20Identification.CreateQualifiedSession(_pduLog);
            }

            await OpenAndTrackAsync(interfaceId, session, null, ct).ConfigureAwait(false);
            return session;
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    public async Task<IDiagnosticSession> OpenSession(
        string interfaceId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        await _sessionGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await OpenSessionCoreAsync(interfaceId, ct).ConfigureAwait(false);
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    private async Task<IDiagnosticSession> OpenSessionCoreAsync(string interfaceId, CancellationToken ct)
    {
        if (await GetExistingSessionAsync(interfaceId).ConfigureAwait(false) is { } existing)
        {
            if (existing is IKwpIdentificationSession)
            {
                throw new InvalidOperationException("Stäng TP 2.0-sessionen innan en annan rutt öppnas.");
            }
            return existing;
        }

        var interfaces = await GetAvailableInterfaces(ct);
        var descriptor = interfaces.FirstOrDefault(d => d.Id == interfaceId)
            ?? throw new KeyNotFoundException($"No interface with id '{interfaceId}' was discovered.");
        ValidateQualificationTechnology(descriptor);

        IDiagnosticSession session;
        if (descriptor.Technology == "J2534")
        {
            // Create qualification context for J2534 session
            var j2534QualContext = _obdQualification != ObdQualificationMode.None
                ? CreateQualificationContext(Guid.NewGuid(), J2534.IsoTpFraming.FirstObdResponseId)
                : ObdQualificationContext.None;

            session = new J2534DiagnosticSession(
                _j2534ClientFactory(_j2534HostExePath, descriptor.LibraryPath),
                j2534QualContext);
        }
        else if (descriptor.Technology == "VAS 6154")
        {
            // Preferred transport: VW's ISO 22900-2 D-PDU API. If it cannot open (DLL missing,
            // cable absent or module busy) fall back to the USB path, then to TCP/DoIP.
            var vasQualContext = _obdQualification != ObdQualificationMode.None
                ? CreateQualificationContext(Guid.NewGuid(), (int)PduConstants.ObdResponseCanId)
                : ObdQualificationContext.None;

            var pduSession = TryCreatePduSession(vasQualContext);
            if (_obdQualification == ObdQualificationMode.Vas && pduSession is null)
            {
                throw new NotSupportedException(
                    "OBD-II-kvalificering över VAS kräver en fungerande D-PDU API-session. USB/TCP-fallback är avstängd.");
            }

            string? pduError = null;
            if (pduSession is not null)
            {
                OperationResult pduResult;
                try
                {
                    pduResult = await pduSession.OpenAsync(ct).ConfigureAwait(false);
                }
                catch
                {
                    await pduSession.DisposeAsync().ConfigureAwait(false);
                    throw;
                }
                if (pduResult.Success)
                {
                    TrackSession(interfaceId, pduSession);
                    return pduSession;
                }

                pduError = pduResult.Message;
                var blockFallback = pduSession.ModuleConnected || pduSession.AmbiguousModuleSelection;
                await pduSession.DisposeAsync().ConfigureAwait(false);

                // Preserve errors on the selected module, and require an unambiguous adapter.
                // OBD-II VAS qualification never falls back to another transport.
                if (blockFallback || _obdQualification == ObdQualificationMode.Vas)
                {
                    throw new InvalidOperationException(
                        $"Failed to open session for interface '{interfaceId}': {pduError}");
                }
            }

            session = !string.IsNullOrEmpty(descriptor.UsbDevicePath)
                ? new Vas6154DiagnosticSession(descriptor.UsbDevicePath)
                : new Vas6154DiagnosticSession(_vasHost, _vasPort);

            return await OpenAndTrackAsync(
                interfaceId,
                session,
                pduError is null ? null : $"D-PDU API: {pduError}",
                ct).ConfigureAwait(false);
        }
        else
        {
            throw new NotSupportedException(
                $"Technology '{descriptor.Technology}' is not supported for interface '{interfaceId}'.");
        }

        OperationResult openResult;
        try
        {
            openResult = await session.OpenAsync(ct);
        }
        catch
        {
            await session.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        if (!openResult.Success)
        {
            await session.DisposeAsync().ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Failed to open session for interface '{interfaceId}': {openResult.Message}");
        }

        TrackSession(interfaceId, session);
        return session;
    }

    private void ValidateQualificationTechnology(DiagnosticInterfaceDescriptor descriptor)
    {
        var required = _obdQualification switch
        {
            ObdQualificationMode.Vas => "VAS 6154",
            ObdQualificationMode.J2534 => "J2534",
            _ => null
        };
        if (required is not null && descriptor.Technology != required)
        {
            throw new NotSupportedException(
                $"OBD-II-kvalificering är låst till {required}. Gränssnittet '{descriptor.Technology}' avvisades utan anslutning eller fallback.");
        }
    }

    private void TrackSession(string interfaceId, IDiagnosticSession session)
    {
        _sessions[interfaceId] = session;

        // Create qualification context bound to this session
        var qualificationContext = _obdQualification != ObdQualificationMode.None
            ? CreateQualificationContext(session.Id, ExpectedResponderCanId(session))
            : ObdQualificationContext.None;

        // Update session with qualification context (for transport boundary enforcement)
        if (session is Vas6154PduSession vasSession)
        {
            vasSession.UpdateQualificationContext(qualificationContext);
        }
        else if (session is J2534DiagnosticSession j2534Session)
        {
            j2534Session.UpdateQualificationContext(qualificationContext);
        }

        // Create boundary (ObdRequestBoundary no longer uses qualification context;
        // enforcement is at transport boundaries: Vas6154PduSession, J2534DiagnosticSession, BridgeServer)
        _obdBoundaries[interfaceId] = new ObdRequestBoundary(new SessionBoundObdClient(session));
    }

    /// <summary>
    /// Updates the qualification context for an existing session (transport boundaries only).
    /// Called when session state changes (e.g., after successful open with actual session ID).
    /// </summary>
    private void UpdateSessionQualificationContext(string interfaceId, IDiagnosticSession session)
    {
        if (_obdQualification == ObdQualificationMode.None)
        {
            return;
        }

        var qualificationContext = CreateQualificationContext(session.Id, ExpectedResponderCanId(session));

        if (session is Vas6154PduSession vasSession)
        {
            vasSession.UpdateQualificationContext(qualificationContext);
        }
        else if (session is J2534DiagnosticSession j2534Session)
        {
            j2534Session.UpdateQualificationContext(qualificationContext);
        }
    }

    private ObdQualificationContext CreateQualificationContext(Guid sessionId, int responderCanId) =>
        _obdQualification == ObdQualificationMode.None
            ? ObdQualificationContext.None
            : ObdQualificationContext.Create(_obdQualification, sessionId, responderCanId, _obdScenario);

    private static int ExpectedResponderCanId(IDiagnosticSession session) =>
        session is Vas6154PduSession
            ? (int)PduConstants.ObdResponseCanId
            : J2534.IsoTpFraming.FirstObdResponseId;

    private Vas6154PduSession? TryCreatePduSession(ObdQualificationContext qualificationContext)
    {
        if (_pduApiFactory is null)
        {
            return null;
        }

        try
        {
            var api = _pduApiFactory();
            return api is null ? null : new Vas6154PduSession(api, _pduLog, qualificationContext: qualificationContext);
        }
        catch
        {
            // A broken D-PDU API installation must not prevent the USB/TCP fallback.
            return null;
        }
    }

    private async Task<IDiagnosticSession> OpenAndTrackAsync(
        string interfaceId,
        IDiagnosticSession session,
        string? context,
        CancellationToken ct)
    {
        OperationResult openResult;
        try
        {
            openResult = await session.OpenAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            await session.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        if (!openResult.Success)
        {
            await session.DisposeAsync().ConfigureAwait(false);
            var message = context is null
                ? openResult.Message
                : $"{openResult.Message} ({context})";
            throw new InvalidOperationException(
                $"Failed to open session for interface '{interfaceId}': {message}");
        }

        TrackSession(interfaceId, session);
        // Update qualification context with actual session ID after successful open
        UpdateSessionQualificationContext(interfaceId, session);
        return session;
    }

    public async Task<IDiagnosticSession> OpenUsbSessionAsync(
        string interfaceId,
        string usbDevicePath,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        if (string.IsNullOrWhiteSpace(usbDevicePath))
        {
            throw new ArgumentException("USB device path is required.", nameof(usbDevicePath));
        }

        await _sessionGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await OpenUsbSessionCoreAsync(interfaceId, usbDevicePath, ct).ConfigureAwait(false);
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    private async Task<IDiagnosticSession> OpenUsbSessionCoreAsync(
        string interfaceId, string usbDevicePath, CancellationToken ct)
    {
        if (await GetExistingSessionAsync(interfaceId).ConfigureAwait(false) is { } existing)
        {
            if (existing is IKwpIdentificationSession)
            {
                throw new InvalidOperationException("Stäng TP 2.0-sessionen innan en annan rutt öppnas.");
            }
            return existing;
        }

        var interfaces = await GetAvailableInterfaces(ct);
        var descriptor = interfaces.FirstOrDefault(d => d.Id == interfaceId)
            ?? throw new KeyNotFoundException($"No interface with id '{interfaceId}' was discovered.");

        if (descriptor.Technology != "VAS 6154")
        {
            throw new NotSupportedException(
                $"USB sessions are only supported for VAS 6154, not '{descriptor.Technology}'.");
        }

        if (_obdQualification != ObdQualificationMode.None)
        {
            throw new NotSupportedException(
                "OBD-II-kvalificering tillåter endast den uttryckligen valda transporten; USB-sessioner är avstängda.");
        }

        var session = new Vas6154DiagnosticSession(usbDevicePath);
        var openResult = await session.OpenUsbAsync(ct).ConfigureAwait(false);

        if (!openResult.Success)
        {
            await session.DisposeAsync().ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Failed to open USB session for interface '{interfaceId}': {openResult.Message}");
        }

        TrackSession(interfaceId, session);
        return session;
    }

    // Called with the lifecycle gate held. A failed D-PDU cancellation can close a tracked session.
    private async ValueTask<IDiagnosticSession?> GetExistingSessionAsync(string interfaceId)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_sessions.TryGetValue(interfaceId, out var session))
        {
            if (session.IsOpen)
            {
                return session;
            }

            _sessions.TryRemove(interfaceId, out _);
            _obdBoundaries.TryRemove(interfaceId, out _);
            await session.DisposeAsync().ConfigureAwait(false);
        }

        if (_sessions.Keys.FirstOrDefault() is { } activeInterfaceId)
        {
            throw new InvalidOperationException(
                $"A session is already open for interface '{activeInterfaceId}'. " +
                $"Close it before opening '{interfaceId}'.");
        }

        return null;
    }

    public Task CloseSession(string interfaceId, CancellationToken ct = default) =>
        CloseSessionCoreAsync(interfaceId, null, ct);

    public Task CloseSessionIfCurrentAsync(string interfaceId, IDiagnosticSession expected,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        return CloseSessionCoreAsync(interfaceId, expected, ct);
    }

    private async Task CloseSessionCoreAsync(string interfaceId, IDiagnosticSession? expected, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        await _sessionGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_sessions.TryGetValue(interfaceId, out var session) &&
                (expected is null || ReferenceEquals(session, expected)))
            {
                _sessions.TryRemove(interfaceId, out _);
                _obdBoundaries.TryRemove(interfaceId, out _);
                try
                {
                    var result = await session.CloseAsync(ct).ConfigureAwait(false);
                    if (session is IKwpIdentificationSession && !result.Success)
                    {
                        throw new IOException(result.Message);
                    }
                }
                finally
                {
                    await session.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    public async Task<bool> TryGetSessionIsOpen(
        string interfaceId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            return false;
        }

        if (!_sessions.TryGetValue(interfaceId, out var session))
        {
            return false;
        }

        // J2534: bridge process may have exited. VAS: TCP peer may have dropped.
        return session.IsOpen;
    }

    public IDiagnosticSession? TryGetOpenSession(string interfaceId) =>
        _sessions.TryGetValue(interfaceId, out var session) && session.IsOpen ? session : null;

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public async ValueTask DisposeAsync()
    {
        await _sessionGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            // The lifecycle gate permits at most one tracked interface.
            if (_sessions.Keys.FirstOrDefault() is { } id && _sessions.TryRemove(id, out var session))
            {
                _obdBoundaries.TryRemove(id, out _);
                await session.DisposeAsync().ConfigureAwait(false);
            }
            _obdBoundaries.Clear();
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    public async Task<ObdIIResult> SendObdRequestAsync(
        string interfaceId,
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        if (!_sessions.TryGetValue(interfaceId, out var session))
        {
            throw new KeyNotFoundException($"No open session for interface '{interfaceId}'.");
        }

        // Boundary should already exist from TrackSession; create only if missing (defensive)
        var boundary = _obdBoundaries.GetOrAdd(interfaceId, _ =>
            new ObdRequestBoundary(new SessionBoundObdClient(session)));
        return await boundary.SendRequestAsync(request, timeout, ct).ConfigureAwait(false);
    }

    public async Task<UdsResult> SendUdsRequestAsync(
        string interfaceId,
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        if (!_sessions.TryGetValue(interfaceId, out var session))
        {
            return UdsResult.Failed($"No open session for interface '{interfaceId}'.");
        }

        if (_obdQualification != ObdQualificationMode.None)
        {
            return UdsResult.Failed(
                "UDS-trafik är avstängd under kontrollerad OBD-II-kvalificering. Förfrågan skickades inte.");
        }

        return await session.SendUdsRequestAsync(canId, payload, timeout, ct).ConfigureAwait(false);
    }

    public async Task<int?> TryReadBatteryMillivoltsAsync(
        string interfaceId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            return null;
        }

        if (!_sessions.TryGetValue(interfaceId, out var session) || !session.IsOpen)
        {
            return null;
        }

        return await session.ReadBatteryMillivoltsAsync(ct).ConfigureAwait(false);
    }

    private sealed class SessionBoundObdClient(IDiagnosticSession session) : IOBDIIClient, IObdSessionContext
    {
        public bool IsOpen => session.IsOpen;
        public Guid? SessionId => session.IsOpen ? session.Id : null;
        public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public Task<ObdIIResult> SendRequestAsync(ObdIIRequest request, TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) =>
            session.SendObdRequestAsync(request, timeout, cancellationToken);
    }
}
