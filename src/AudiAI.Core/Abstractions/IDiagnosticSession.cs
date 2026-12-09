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

    Task<OperationResult> OpenAsync(CancellationToken cancellationToken = default);

    Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default);

    /// <summary>Sends an OBD-II request over the open session.</summary>
    Task<ObdIIResult> SendObdRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);
}
