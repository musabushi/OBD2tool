namespace AudiAI.App.ViewModels;

/// <summary>
/// Verification state of an ECU in the topology view.
/// Distinguishes catalogue-only expectations from physically discovered and verified ECUs.
/// </summary>
public enum EcuVerificationState
{
    /// <summary>ECU is expected from the vehicle profile catalogue but has not been scanned.</summary>
    CatalogueExpected,

    /// <summary>ECU responded to a scan request but DTC read has not been verified.</summary>
    Discovered,

    /// <summary>ECU responded and DTC read succeeded (UDS 0x19 0x02).</summary>
    Verified,

    /// <summary>ECU response originated from the simulator.</summary>
    Simulated
}