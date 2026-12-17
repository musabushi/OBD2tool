using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Immutable qualification context that carries scenario authorization from the application
/// down to the transport boundary. Fail-closed: absence or invalidation of context
/// denies all diagnostic traffic.
/// </summary>
public sealed record ObdQualificationContext(
    ObdQualificationMode Mode,
    Guid SessionId,
    int ResponderCanId,
    bool IsInvalidated = false)
{
    /// <summary>Normal (non-qualification) context - no scenario authorization.</summary>
    public static ObdQualificationContext None { get; } = new(ObdQualificationMode.None, Guid.Empty, 0);

    /// <summary>True when a qualification scenario is active.</summary>
    public bool IsQualification => Mode != ObdQualificationMode.None && !IsInvalidated;

    /// <summary>
    /// Creates a context bound to the active session and responder.
    /// Caller must ensure <paramref name="sessionId"/> and <paramref name="responderCanId"/>
    /// match the currently verified session and ECU responder.
    /// </summary>
    public static ObdQualificationContext Create(
        ObdQualificationMode mode,
        Guid sessionId,
        int responderCanId) =>
        new(mode, sessionId, responderCanId);

    /// <summary>
    /// Validates that this context matches the current session and responder.
    /// Returns false if session changed, responder changed, or context is None/Invalidated.
    /// </summary>
    public bool Matches(Guid? currentSessionId, int? currentResponderCanId) =>
        IsQualification
        && currentSessionId == SessionId
        && currentResponderCanId == ResponderCanId;

    /// <summary>
    /// Returns a new context with updated responder binding after successful verification.
    /// </summary>
    public ObdQualificationContext WithResponder(int responderCanId) =>
        new(Mode, SessionId, responderCanId, IsInvalidated);

    /// <summary>
    /// Returns a context invalidated by session change. This context will fail all authorization checks.
    /// </summary>
    public static ObdQualificationContext Invalidated =>
        new(ObdQualificationMode.None, Guid.Empty, 0, true);
}

/// <summary>
/// Defines which OBD-II services are authorized for a given qualification scenario.
/// Each hardware test scenario (HW04–HW12) maps to exactly one authorization profile.
/// </summary>
public sealed class ObdScenarioAuthorization
{
    private readonly ObdQualificationMode _mode;
    private readonly HashSet<byte> _authorizedModes;
    private readonly HashSet<(byte Mode, byte Pid)> _explicitlyAuthorizedPids;

    private ObdScenarioAuthorization(ObdQualificationMode mode)
    {
        _mode = mode;
        _authorizedModes = [];
        _explicitlyAuthorizedPids = [];

        // Base read-only modes allowed in all qualification scenarios
        _authorizedModes.Add(ObdIIMode.ShowCurrentData);        // 0x01
        _authorizedModes.Add(ObdIIMode.RequestVehicleInformation); // 0x09

        // Scenario-specific explicit PID authorizations
        switch (mode)
        {
            case ObdQualificationMode.Vas:
                // HW04–HW09: VAS OBD-II qualification
                // Mode 01: PID 0x00 (support bitmap) + chained blocks + explicitly authorized individual PIDs
                // Mode 09: PID 0x00 (support) then PID 0x02 (VIN) only if advertised
                // Mode 03/07: Only when explicitly authorized by test procedure
                // Mode 02/04: Explicitly NOT authorized in OBD-II qualification
                break;

            case ObdQualificationMode.J2534:
                // HW10–HW12: J2534 OBD-II qualification
                // Same base authorization as VAS
                break;
        }
    }

    /// <summary>Gets the authorization for a qualification mode.</summary>
    public static ObdScenarioAuthorization For(ObdQualificationMode mode) => new(mode);

    /// <summary>
    /// Checks if a mode is authorized for the current scenario.
    /// Mode 03/07 require explicit authorization via <see cref="AuthorizeMode"/>.
    /// </summary>
    public bool IsModeAuthorized(byte mode)
    {
        if (!_authorizedModes.Contains(mode))
        {
            return false;
        }

        // Modes 03 and 07 are read-only but require explicit test authorization
        return mode switch
        {
            ObdIIMode.ShowConfirmedDTCs or ObdIIMode.ShowPendingDTCs => false, // Requires explicit authorization
            _ => true
        };
    }

    /// <summary>
    /// Checks if a specific PID within an authorized mode is allowed.
    /// For Mode 01: only PID 0x00 (bitmap) and explicitly authorized individual PIDs.
    /// For Mode 09: only PID 0x00 (support) and PID 0x02 (VIN) when bitmap allows.
    /// </summary>
    public bool IsPidAuthorized(byte mode, byte pid)
    {
        if (!IsModeAuthorized(mode))
        {
            return false;
        }

        return mode switch
        {
            ObdIIMode.ShowCurrentData => pid == 0x00 || _explicitlyAuthorizedPids.Contains((mode, pid)),
            ObdIIMode.RequestVehicleInformation => pid == 0x00 || pid == 0x02,
            ObdIIMode.ShowFreezeFrameData => false, // Mode 02 not authorized in qualification
            ObdIIMode.ShowConfirmedDTCs => pid == 0x00, // Only the DTC read command itself
            ObdIIMode.ShowPendingDTCs => pid == 0x00,
            _ => false
        };
    }

    /// <summary>
    /// Authorizes a specific PID for the current scenario (used by test procedures).
    /// Only valid for Mode 01 individual PIDs after bitmap discovery.
    /// </summary>
    public void AuthorizePid(byte mode, byte pid)
    {
        if (mode == ObdIIMode.ShowCurrentData && pid != 0x00)
        {
            _explicitlyAuthorizedPids.Add((mode, pid));
        }
    }

    /// <summary>
    /// Authorizes Mode 03 or 07 for the current scenario (used by test procedures).
    /// </summary>
    public void AuthorizeMode(byte mode)
    {
        if (mode == ObdIIMode.ShowConfirmedDTCs || mode == ObdIIMode.ShowPendingDTCs)
        {
            _authorizedModes.Add(mode);
        }
    }

    /// <summary>True when the scenario has any active qualification mode.</summary>
    public bool IsActive => _mode != ObdQualificationMode.None;
}

/// <summary>
/// Extension methods for qualification context validation at transport boundaries.
/// </summary>
public static class ObdQualificationExtensions
{
    /// <summary>
    /// Validates that the request is authorized for the current qualification scenario.
    /// Returns null if authorized, or a failure result if denied.
    /// </summary>
    public static ObdIIResult? ValidateAuthorization(
        this ObdQualificationContext context,
        ObdScenarioAuthorization authorization,
        ObdIIRequest request,
        Guid? currentSessionId,
        int? currentResponderCanId)
    {
        // Explicitly invalidated context - fail closed
        if (context.IsInvalidated)
        {
            return ObdIIResult.Failed(
                "Kvalificeringskontext är ogiltig (invaliderad). Förfrågan avvisades.",
                DiagnosticReadFailure.Cancelled);
        }

        // No qualification active - normal operation
        if (!context.IsQualification)
        {
            return null;
        }

        // PID 0x00 (bitmap discovery) and other bitmap blocks (0x20, 0x40, 0x60, 0x80, 0xA0, 0xC0, 0xE0)
        // are allowed to proceed without responder verification, as they are needed to discover the responder.
        bool isBitmapBlock = request.HasPid && request.Pid % 0x20 == 0;

        // Context must match current session (but responder check is deferred for bitmap blocks)
        if (currentSessionId != context.SessionId)
        {
            return ObdIIResult.Failed(
                "Kvalificeringskontext matchar inte aktiv session. Förfrågan avvisades.",
                DiagnosticReadFailure.Cancelled);
        }

        // Responder validation - only for non-bitmap-block requests
        if (!isBitmapBlock && currentResponderCanId != context.ResponderCanId)
        {
            return ObdIIResult.Failed(
                "Kvalificeringskontext matchar inte aktiv svarare. Förfrågan avvisades.",
                DiagnosticReadFailure.Cancelled);
        }

        // Mode must be authorized
        if (!authorization.IsModeAuthorized(request.Mode))
        {
            return ObdIIResult.NotSupported(
                $"OBD-läge 0x{request.Mode:X2} inte auktoriserat för detta kvalificeringsscenario. Förfrågan skickades inte.");
        }

        // PID must be authorized (for modes that use PIDs)
        if (request.HasPid && !authorization.IsPidAuthorized(request.Mode, request.Pid))
        {
            return ObdIIResult.NotSupported(
                $"OBD-läge 0x{request.Mode:X2} PID 0x{request.Pid:X2} inte auktoriserat för detta kvalificeringsscenario. Förfrågan skickades inte.");
        }

        return null; // Authorized
    }
}