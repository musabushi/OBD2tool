using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Immutable qualification context that carries transport, scenario, session and responder
/// binding from the application down to the transport boundary. Fail-closed: absence of a
/// valid scenario, invalidation, session mismatch or responder mismatch denies traffic.
/// </summary>
public sealed record ObdQualificationContext(
    ObdQualificationMode Mode,
    Guid SessionId,
    int ResponderCanId,
    bool IsInvalidated = false,
    ObdQualificationScenario Scenario = ObdQualificationScenario.None)
{
    /// <summary>Normal (non-qualification) context - no scenario authorization.</summary>
    public static ObdQualificationContext None { get; } = new(ObdQualificationMode.None, Guid.Empty, 0);

    /// <summary>True when qualification was requested and the context has not been invalidated.</summary>
    public bool IsQualification => Mode != ObdQualificationMode.None && !IsInvalidated;

    /// <summary>True when the context carries a scenario that belongs to the selected transport.</summary>
    public bool HasValidScenario =>
        Mode != ObdQualificationMode.None &&
        ObdQualificationPolicy.IsScenarioValidForMode(Scenario, Mode);

    /// <summary>True when any qualification gate applies (active or explicitly invalidated).</summary>
    public bool HasQualificationGate => Mode != ObdQualificationMode.None || IsInvalidated;

    /// <summary>
    /// Creates a context bound to the active session, responder and qualification scenario.
    /// </summary>
    public static ObdQualificationContext Create(
        ObdQualificationMode mode,
        Guid sessionId,
        int responderCanId,
        ObdQualificationScenario scenario = ObdQualificationScenario.None) =>
        new(mode, sessionId, responderCanId, false, scenario);

    /// <summary>
    /// Creates a transport-scoped context for the x86 bridge host. The bridge enforces
    /// scenario restrictions but does not own the application session/responder binding.
    /// </summary>
    public static ObdQualificationContext CreateTransport(
        ObdQualificationMode mode,
        ObdQualificationScenario scenario) =>
        new(mode, Guid.Empty, 0, false, scenario);

    /// <summary>
    /// Validates that this context matches the current session and responder.
    /// </summary>
    public bool Matches(Guid? currentSessionId, int? currentResponderCanId) =>
        IsQualification
        && currentSessionId == SessionId
        && currentResponderCanId == ResponderCanId;

    /// <summary>Returns a new context with updated responder binding after verification.</summary>
    public ObdQualificationContext WithResponder(int responderCanId) =>
        new(Mode, SessionId, responderCanId, IsInvalidated, Scenario);

    /// <summary>Returns a context invalidated by session change; all checks fail.</summary>
    public static ObdQualificationContext Invalidated =>
        new(ObdQualificationMode.None, Guid.Empty, 0, true);
}

/// <summary>
/// Scenario-specific OBD-II authorization profile. Each HW04-HW12 scenario authorizes only
/// the service and PID set that its documented test procedure requires, including the
/// support-discovery prerequisites of those PIDs.
/// </summary>
public sealed class ObdScenarioAuthorization
{
    private static readonly byte[] AllMode01BitmapBlocks = [0x00, 0x20, 0x40, 0x60, 0x80, 0xA0, 0xC0, 0xE0];

    private readonly ObdQualificationScenario _scenario;
    private readonly HashSet<byte> _authorizedModes = [];
    private readonly HashSet<byte> _authorizedMode01Pids = [];
    private readonly HashSet<byte> _authorizedMode09Pids = [];
    private readonly bool _allMode01Pids = false;

    private ObdScenarioAuthorization(ObdQualificationScenario scenario)
    {
        _scenario = scenario;
        switch (scenario)
        {
            case ObdQualificationScenario.HW04:
            case ObdQualificationScenario.HW10:
                // Transport/PID qualification: support bitmap discovery ONLY.
                // Only the 8 bitmap blocks (0x00, 0x20..0xE0) are authorized.
                // Individual measurement PIDs are NOT authorized even if advertised.
                _authorizedModes.Add(ObdIIMode.ShowCurrentData);
                _authorizedMode01Pids.UnionWith(AllMode01BitmapBlocks);
                // _allMode01Pids remains false - no individual PIDs allowed
                break;

            case ObdQualificationScenario.HW05:
                // Coolant temperature (Mode 01 PID 0x05) with PID 0x00 bitmap discovery.
                _authorizedModes.Add(ObdIIMode.ShowCurrentData);
                _authorizedMode01Pids.Add(0x00);
                _authorizedMode01Pids.Add(0x05);
                break;

            case ObdQualificationScenario.HW06:
                // Control module voltage (Mode 01 PID 0x42); 0x00/0x20/0x40 chain is the
                // support-discovery prerequisite.
                _authorizedModes.Add(ObdIIMode.ShowCurrentData);
                _authorizedMode01Pids.Add(0x00);
                _authorizedMode01Pids.Add(0x20);
                _authorizedMode01Pids.Add(0x40);
                _authorizedMode01Pids.Add(0x42);
                break;

            case ObdQualificationScenario.HW07:
                // Engine RPM (Mode 01 PID 0x0C) with PID 0x00 bitmap discovery.
                _authorizedModes.Add(ObdIIMode.ShowCurrentData);
                _authorizedMode01Pids.Add(0x00);
                _authorizedMode01Pids.Add(0x0C);
                break;

            case ObdQualificationScenario.HW08:
                // Confirmed DTC retrieval (Mode 03) with its mandatory Mode 01 PID 0x01
                // monitor-status prerequisite and the PID 0x00 support bitmap.
                _authorizedModes.Add(ObdIIMode.ShowCurrentData);
                _authorizedModes.Add(ObdIIMode.ShowConfirmedDTCs);
                _authorizedMode01Pids.Add(0x00);
                _authorizedMode01Pids.Add(0x01);
                break;

            case ObdQualificationScenario.HW09:
                // Mode 09 VIN retrieval: PID 0x00 support discovery then PID 0x02 only when
                // the bitmap advertises it. No Mode 01 or Mode 03 traffic is authorized.
                _authorizedModes.Add(ObdIIMode.RequestVehicleInformation);
                _authorizedMode09Pids.Add(0x00);
                _authorizedMode09Pids.Add(0x02);
                break;

            case ObdQualificationScenario.HW11:
                // J2534 coolant (0x05), control module voltage (0x42) and engine RPM (0x0C),
                // including the support-discovery chain required for PID 0x42.
                _authorizedModes.Add(ObdIIMode.ShowCurrentData);
                _authorizedMode01Pids.Add(0x00);
                _authorizedMode01Pids.Add(0x20);
                _authorizedMode01Pids.Add(0x40);
                _authorizedMode01Pids.Add(0x05);
                _authorizedMode01Pids.Add(0x0C);
                _authorizedMode01Pids.Add(0x42);
                break;

            case ObdQualificationScenario.HW12:
                // J2534 confirmed DTC (Mode 03 with Mode 01 PID 0x01 prerequisite) and
                // Mode 09 VIN (PID 0x00 support discovery then PID 0x02).
                _authorizedModes.Add(ObdIIMode.ShowCurrentData);
                _authorizedModes.Add(ObdIIMode.ShowConfirmedDTCs);
                _authorizedModes.Add(ObdIIMode.RequestVehicleInformation);
                _authorizedMode01Pids.Add(0x00);
                _authorizedMode01Pids.Add(0x01);
                _authorizedMode09Pids.Add(0x00);
                _authorizedMode09Pids.Add(0x02);
                break;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(scenario), scenario, "Ogiltigt OBD-II-kvalificeringsscenario.");
        }
    }

    public ObdQualificationScenario Scenario => _scenario;

    public static ObdScenarioAuthorization For(ObdQualificationScenario scenario) => new(scenario);

    public bool IsModeAuthorized(byte mode) => _authorizedModes.Contains(mode);

    public bool IsPidAuthorized(byte mode, byte pid) => mode switch
    {
        ObdIIMode.ShowCurrentData => _authorizedModes.Contains(mode) &&
            (_allMode01Pids || _authorizedMode01Pids.Contains(pid)),
        ObdIIMode.ShowConfirmedDTCs => _authorizedModes.Contains(mode) && pid == 0x00,
        ObdIIMode.RequestVehicleInformation => _authorizedModes.Contains(mode) && _authorizedMode09Pids.Contains(pid),
        _ => false
    };
}

/// <summary>
/// Validation helpers used at the app session boundary and at the x86 bridge boundary.
/// </summary>
public static class ObdQualificationExtensions
{
    /// <summary>
    /// Validates scenario, mode and PID authorization only. Used by the bridge host, which
    /// enforces scenario restrictions but does not own the application session binding.
    /// Returns null when authorized, or a failure result when denied.
    /// </summary>
    public static ObdIIResult? ValidateScenarioAuthorization(
        this ObdQualificationContext context,
        ObdIIRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Explicitly invalidated context - fail closed.
        if (context.IsInvalidated)
        {
            return ObdIIResult.Failed(
                "Kvalificeringskontext är ogiltig (invaliderad). Förfrågan avvisades.",
                DiagnosticReadFailure.Cancelled);
        }

        // No qualification active and no stray scenario identifier - normal operation.
        if (context.Mode == ObdQualificationMode.None &&
            context.Scenario == ObdQualificationScenario.None)
        {
            return null;
        }

        // Missing, invalid or mismatched scenario identifier - fail closed.
        if (!context.HasValidScenario)
        {
            return ObdIIResult.Failed(
                $"Kvalificeringskontext saknar giltig scenarieidentifierare för transport {context.Mode}. Förfrågan avvisades.",
                DiagnosticReadFailure.Cancelled);
        }

        var authorization = ObdScenarioAuthorization.For(context.Scenario);
        if (!authorization.IsModeAuthorized(request.Mode))
        {
            return ObdIIResult.NotSupported(
                $"OBD-läge 0x{request.Mode:X2} inte auktoriserat för kvalificeringsscenario {context.Scenario}. Förfrågan skickades inte.");
        }

        if (request.HasPid && !authorization.IsPidAuthorized(request.Mode, request.Pid))
        {
            return ObdIIResult.NotSupported(
                $"OBD-läge 0x{request.Mode:X2} PID 0x{request.Pid:X2} inte auktoriserat för kvalificeringsscenario {context.Scenario}. Förfrågan skickades inte.");
        }

        return null;
    }

    /// <summary>
    /// Validates scenario authorization plus session and responder binding at the actual
    /// application transport boundary. Returns null when authorized.
    /// </summary>
    public static ObdIIResult? ValidateTransportBoundary(
        this ObdQualificationContext context,
        ObdIIRequest request,
        Guid? currentSessionId,
        int? currentResponderCanId)
    {
        var scenarioFailure = context.ValidateScenarioAuthorization(request);
        if (scenarioFailure is not null)
        {
            return scenarioFailure;
        }

        if (context.Mode == ObdQualificationMode.None)
        {
            return null;
        }

        if (currentSessionId != context.SessionId)
        {
            return ObdIIResult.Failed(
                "Kvalificeringskontext matchar inte aktiv session. Förfrågan avvisades.",
                DiagnosticReadFailure.Cancelled);
        }

        // PID 0x00 and the chained 0x20..0xE0 blocks are support discovery; responder
        // binding applies to individual PIDs and all other services.
        var isBitmapBlock = request.Mode == ObdIIMode.ShowCurrentData &&
            request.HasPid &&
            request.Pid % 0x20 == 0;
        if (!isBitmapBlock && currentResponderCanId != context.ResponderCanId)
        {
            return ObdIIResult.Failed(
                "Kvalificeringskontext matchar inte aktiv svarare. Förfrågan avvisades.",
                DiagnosticReadFailure.Cancelled);
        }

        return null;
    }
}
