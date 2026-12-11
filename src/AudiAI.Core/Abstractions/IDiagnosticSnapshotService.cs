using AudiAI.Core.Models;

namespace AudiAI.Core.Abstractions;

/// <summary>
/// Captures a fresh read-only diagnostic snapshot through the existing serialized OBD-II
/// service. It never opens a connection on its own and never sends anything but reads.
/// </summary>
public interface IDiagnosticSnapshotService
{
    bool IsOpen { get; }

    /// <summary>Attaches to an already open session. Never auto-connects.</summary>
    Task AttachAsync(CancellationToken cancellationToken = default);

    Task<SnapshotResult> CaptureAsync(
        VehicleProfile vehicle,
        IReadOnlyList<SensorDefinition> sensors,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);
}
