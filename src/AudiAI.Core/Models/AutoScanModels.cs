namespace AudiAI.Core.Models;

/// <summary>
/// Status of an ECU during Auto-Scan.
/// </summary>
public enum AutoScanEcuStatus
{
    /// <summary>A positive DTC response explicitly contained zero records.</summary>
    Ok = 0,

    /// <summary>ECU responded, one or more DTCs present.</summary>
    Fault = 1,

    /// <summary>The transport completed a receive attempt without a reply.</summary>
    NoResponse = 2,

    /// <summary>ECU was skipped (session closed, user cancelled).</summary>
    Skipped = 3,
    Responded = 4,
    Unsupported = 5,
    CommunicationError = 6
}

/// <summary>
/// Result for a single ECU in an Auto-Scan.
/// </summary>
/// <param name="CanId">Physical CAN request ID (e.g., 0x7E0).</param>
/// <param name="Name">Display name from catalogue (e.g., "01 – Motor").</param>
/// <param name="Vin">Vehicle Identification Number read via UDS 0x22 F190, or empty string.</param>
/// <param name="DtcCount">Number of DTCs read via UDS 0x19 0x02.</param>
/// <param name="Status">Overall status of this ECU.</param>
/// <param name="Note">Additional info (timeout reason, unsupported service, etc.).</param>
public readonly record struct AutoScanEcuResult(
    uint CanId,
    string Name,
    string Vin,
    int DtcCount,
    AutoScanEcuStatus Status,
    string Note)
{
    public bool DtcReadSucceeded { get; init; }
    public int? VerifiedDtcCount => DtcReadSucceeded ? DtcCount : null;
}

public sealed record AutoScanSource(Guid SessionId, string InterfaceId, string Adapter, UdsReadRoute Route);

/// <summary>
/// Complete result of an Auto-Scan run.
/// </summary>
/// <param name="Results">Per-ECU results in catalogue order.</param>
/// <param name="ReportPath">Full path to the saved VCDS-format text report.</param>
/// <param name="StartedAt">When the scan started.</param>
/// <param name="CompletedAt">When the scan finished.</param>
public readonly record struct AutoScanResult(
    IReadOnlyList<AutoScanEcuResult> Results,
    string ReportPath,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt)
{
    public AutoScanSource? Source { get; init; }
}
