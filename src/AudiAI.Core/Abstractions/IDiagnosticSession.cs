namespace AudiAI.Core.Abstractions;

/// <summary>
/// A single read-only diagnostic session against one vehicle.
/// Implemented in a later phase; nothing in Phase 1 opens a session.
/// </summary>
public interface IDiagnosticSession : IAsyncDisposable
{
    Guid Id { get; }

    string InterfaceName { get; }

    bool IsOpen { get; }

    Task<OperationResult> OpenAsync(CancellationToken cancellationToken = default);

    Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default);
}
