namespace AudiAI.Core.Models;

/// <summary>
/// A fresh read-only snapshot of the vehicle: what was actually read in one pass, nothing
/// inferred. VIN is included for display but must never be sent to an external AI provider.
/// </summary>
public sealed record DiagnosticSnapshot(
    VehicleProfile Vehicle,
    string? Vin,
    IReadOnlyList<DtcRecord> Dtcs,
    IReadOnlyList<SensorReading> LiveData,
    DateTimeOffset CapturedUtc);

/// <summary>Result of capturing a snapshot. <see cref="Snapshot"/> is only set when live.</summary>
public sealed record SnapshotResult(
    ReadingStatus Status,
    DiagnosticSnapshot? Snapshot,
    string Message);
