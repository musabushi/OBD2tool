using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Core.Abstractions;

/// <summary>
/// A single read-only diagnostic session against one vehicle.
/// </summary>
public interface IDiagnosticSession : IAsyncDisposable
{
    Guid Id { get; }

    string InterfaceName { get; }

    bool IsOpen { get; }

    /// <summary>True when the session is connected to a simulator rather than physical hardware.</summary>
    bool IsSimulated { get; }

    /// <summary>The documented, source-correlated read route, if the transport exposes one.</summary>
    UdsReadRoute? UdsReadRoute => null;

    Task<OperationResult> OpenAsync(CancellationToken cancellationToken = default);

    Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default);

    /// <summary>Sends an OBD-II request over the open session.</summary>
    Task<ObdIIResult> SendObdRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a read-only UDS request on <paramref name="canId"/> and returns the raw ECU
    /// response. Only <c>0x22</c> and <c>0x19 0x02</c> are meaningful here; the caller is
    /// responsible for never encoding a write service.
    /// </summary>
    Task<UdsResult> SendUdsRequestAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Read-only battery voltage on the vehicle connector in millivolts (J2534 READ_VBATT),
    /// or null when the technology cannot report it. Never sends anything to the vehicle.
    /// </summary>
    Task<int?> ReadBatteryMillivoltsAsync(CancellationToken cancellationToken = default);
}
