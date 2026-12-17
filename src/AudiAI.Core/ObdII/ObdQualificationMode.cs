namespace AudiAI.Core.ObdII;

/// <summary>Explicit transport selected for a controlled OBD-II qualification run.</summary>
public enum ObdQualificationMode
{
    None,
    Vas,
    J2534
}

/// <summary>
/// Explicit hardware qualification scenario. HW04-HW09 belong to VAS D-PDU and
/// HW10-HW12 belong to J2534. A qualification run must name exactly one scenario
/// so the transport boundary can authorize only the requests that scenario needs.
/// </summary>
public enum ObdQualificationScenario
{
    None,
    HW04,
    HW05,
    HW06,
    HW07,
    HW08,
    HW09,
    HW10,
    HW11,
    HW12
}
