using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Bridge;
using AudiAI.Core.Abstractions;

namespace AudiAI.Communication.Sessions;

/// <summary>
/// A J2534 diagnostic session. It wraps a <see cref="BridgeClient"/> that talks to the
/// 32-bit J2534 host process over stdin/stdout (the host from Task 2) and exposes the
/// read-only <see cref="IDiagnosticSession"/> surface: open, close and dispose.
/// The session owns the lifetime of its <see cref="BridgeClient"/> via <see cref="DisposeAsync"/>.
/// </summary>
public sealed class J2534DiagnosticSession : IDiagnosticSession
{
    private readonly BridgeClient _client;
    private int _deviceId = -1;

    public J2534DiagnosticSession(BridgeClient client)
    {
        _client = client ?? throw new System.ArgumentNullException(nameof(client));
        Id = Guid.NewGuid();
    }

    public Guid Id { get; }

    public string InterfaceName => "J2534";

    public bool IsOpen { get; private set; }

    public async Task<OperationResult> OpenAsync(CancellationToken cancellationToken = default)
    {
        if (IsOpen)
        {
            return OperationResult.Ok("J2534 session is already open.");
        }

        _deviceId = await _client.OpenAsync(null, cancellationToken).ConfigureAwait(false);
        IsOpen = true;
        return OperationResult.Ok();
    }

    public async Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default)
    {
        if (!IsOpen)
        {
            return OperationResult.Ok("J2534 session is not open.");
        }

        await _client.CloseAsync(_deviceId, cancellationToken).ConfigureAwait(false);
        IsOpen = false;
        return OperationResult.Ok();
    }

    public async ValueTask DisposeAsync()
    {
        if (IsOpen)
        {
            IsOpen = false;
            try
            {
                await _client.CloseAsync(_deviceId, CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort close: the transport may already be gone.
            }
        }

        await _client.DisposeAsync().ConfigureAwait(false);
    }
}
