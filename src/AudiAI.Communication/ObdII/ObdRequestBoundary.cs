using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Fail-closed Mode 01 request boundary. A PID is sent only after its bitmap block has been
/// verified for the current session and responder. Bitmap chaining follows the ECU's advertised
/// next-block bit, responses must echo the requested mode/PID, and verified support is reused
/// until the session changes or closes.
/// </summary>
public sealed class ObdRequestBoundary : IOBDIIClient, IObdSessionContext, IDisposable
{
    private readonly IOBDIIClient _inner;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<byte, byte[]> _bitmaps = [];
    private Guid? _sessionId;
    private bool _wasOpen;
    private bool _responderKnown;
    private int? _responderCanId;
    private bool _discoveryComplete;

    public ObdRequestBoundary(IOBDIIClient client)
    {
        _inner = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>Avoids nesting boundaries and therefore avoids duplicate discovery requests.</summary>
    public static IOBDIIClient Ensure(IOBDIIClient client) =>
        client is ObdRequestBoundary existing
            ? existing
            : new ObdRequestBoundary(client);

    public bool IsOpen => _inner.IsOpen;

    public Guid? SessionId => (_inner as IObdSessionContext)?.SessionId;

    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ResetSupport();
            await _inner.OpenAsync(cancellationToken).ConfigureAwait(false);
            SynchronizeSession();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task CloseAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _inner.CloseAsync(cancellationToken).ConfigureAwait(false);
            ResetSupport();
            _wasOpen = false;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ObdIIResult> SendRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            SynchronizeSession();

            // Qualification enforcement is performed at transport boundaries (Vas6154PduSession, J2534DiagnosticSession, BridgeServer).
            // ObdRequestBoundary focuses on bitmap discovery, responder validation, and session tracking.

            if (request.Mode != ObdIIMode.ShowCurrentData)
            {
                return await SendRawAsync(request, timeout, cancellationToken, validateMode01: false)
                    .ConfigureAwait(false);
            }

            if (!request.HasPid || request.Data.Count != 0)
            {
                return Invalid("Mode 01-förfrågan har ogiltig form och skickades inte.");
            }

            return IsBitmapBlock(request.Pid)
                ? await SendBitmapAsync(request.Pid, timeout, cancellationToken).ConfigureAwait(false)
                : await SendIndividualAsync(request.Pid, timeout, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<ObdIIResult> SendIndividualAsync(
        byte pid, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        var support = await EnsureBlockAsync(ObdPidSupport.BlockPidFor(pid), timeout, cancellationToken)
            .ConfigureAwait(false);
        if (!support.Success)
        {
            return support;
        }

        if (!_bitmaps.TryGetValue(ObdPidSupport.BlockPidFor(pid), out var bitmap) ||
            !ObdPidSupport.Supports(bitmap, pid))
        {
            return ObdIIResult.NotSupported(
                $"ECU:n annonserar inte Mode 01 PID 0x{pid:X2}. Förfrågan skickades inte.");
        }

        return await SendRawAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, pid),
            timeout, cancellationToken, validateMode01: true).ConfigureAwait(false);
    }

    private async Task<ObdIIResult> SendBitmapAsync(
        byte blockPid, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        var support = await EnsureBlockAsync(blockPid, timeout, cancellationToken).ConfigureAwait(false);
        if (!support.Success)
        {
            return support;
        }

        var bitmap = _bitmaps[blockPid];
        return ObdIIResult.Ok(new ObdIIResponse(0x41, blockPid, bitmap)
        {
            ResponderCanId = _responderCanId
        });
    }

    private async Task<ObdIIResult> EnsureBlockAsync(
        byte requestedBlock, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        if (_bitmaps.ContainsKey(requestedBlock))
        {
            return ObdIIResult.Ok(new ObdIIResponse(0x41, requestedBlock, _bitmaps[requestedBlock]));
        }

        if (_discoveryComplete)
        {
            return ObdIIResult.NotSupported(
                $"ECU:n annonserar inte PID-bitmapblock 0x{requestedBlock:X2}. Förfrågan skickades inte.");
        }

        byte current = 0x00;
        if (!_bitmaps.ContainsKey(current))
        {
            var first = await SendRawAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, current),
                timeout, cancellationToken, validateMode01: true).ConfigureAwait(false);
            if (!first.Success || first.Response is null)
            {
                return first;
            }

            RememberBitmap(current, first.Response);
        }

        while (current != requestedBlock)
        {
            if (current > requestedBlock || current == 0xE0)
            {
                return Invalid("Ogiltig PID-bitmapblockföljd. Förfrågan skickades inte.");
            }

            var next = (byte)(current + 0x20);
            if (!ObdPidSupport.Supports(_bitmaps[current], next))
            {
                _discoveryComplete = true;
                return ObdIIResult.NotSupported(
                    $"ECU:n annonserar inte PID-bitmapblock 0x{next:X2}. Förfrågan skickades inte.");
            }

            if (!_bitmaps.ContainsKey(next))
            {
                var result = await SendRawAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, next),
                    timeout, cancellationToken, validateMode01: true).ConfigureAwait(false);
                if (!result.Success || result.Response is null)
                {
                    return result;
                }

                RememberBitmap(next, result.Response);
            }

            current = next;
        }

        return ObdIIResult.Ok(new ObdIIResponse(0x41, requestedBlock, _bitmaps[requestedBlock]));
    }

    private void RememberBitmap(byte blockPid, ObdIIResponse response)
    {
        _bitmaps[blockPid] = response.Data.ToArray();
        _discoveryComplete = blockPid == 0xE0 ||
            !ObdPidSupport.Supports(response.Data, (byte)(blockPid + 0x20));
    }

    private async Task<ObdIIResult> SendRawAsync(
        ObdIIRequest request, TimeSpan? timeout, CancellationToken cancellationToken, bool validateMode01)
    {
        var result = await _inner.SendRequestAsync(request, timeout, cancellationToken).ConfigureAwait(false);
        if (!SessionIsCurrent())
        {
            ResetSupport();
            return ObdIIResult.Failed("Diagnostiksessionen ändrades under OBD-förfrågan.",
                DiagnosticReadFailure.Cancelled);
        }

        if (!validateMode01 || !result.Success)
        {
            return result;
        }

        if (result.Response is not { } response)
        {
            return Invalid("Mode 01-svaret saknade data.");
        }

        if (!response.EchoesMode(ObdIIMode.ShowCurrentData) || response.Pid != request.Pid)
        {
            return Invalid(
                $"OBD-svaret matchar inte förfrågan: mode 0x{response.Mode:X2}, PID 0x{response.Pid:X2}.");
        }

        if (IsBitmapBlock(request.Pid) && response.Data.Count < ObdPidSupport.BitmapLength)
        {
            return Invalid($"PID-bitmapsvaret är för kort ({response.Data.Count} byte, väntade 4).");
        }

        if (!IsBitmapBlock(request.Pid) && response.Data.Count == 0)
        {
            return Invalid($"Mode 01 PID 0x{request.Pid:X2} svarade utan data.");
        }

        if (_responderKnown && response.ResponderCanId != _responderCanId)
        {
            // Support learned from the previous responder must not authorize a different one.
            InvalidateSupport();
            return Invalid("OBD-svaret kommer från en annan ECU än PID-stödet.");
        }

        if (!_responderKnown && IsBitmapBlock(request.Pid) && response.ResponderCanId is { } responderId)
        {
            _responderKnown = true;
            _responderCanId = responderId;
        }

        return result;
    }

    private bool SessionIsCurrent()
    {
        if (!_inner.IsOpen)
        {
            return false;
        }

        return SessionId == _sessionId;
    }

    private void SynchronizeSession()
    {
        if (!_inner.IsOpen)
        {
            ResetSupport();
            _wasOpen = false;
            return;
        }

        var current = SessionId;
        if (!_wasOpen || current != _sessionId)
        {
            ResetSupport();
            _sessionId = current;
        }

        _wasOpen = true;
    }

    private void ResetSupport()
    {
        InvalidateSupport();
        _sessionId = null;
    }

    private void InvalidateSupport()
    {
        _bitmaps.Clear();
        _responderKnown = false;
        _responderCanId = null;
        _discoveryComplete = false;
    }

    private static bool IsBitmapBlock(byte pid) => pid % 0x20 == 0;

    private static ObdIIResult Invalid(string message) =>
        ObdIIResult.Failed(message, DiagnosticReadFailure.InvalidResponse);

    public async ValueTask DisposeAsync()
    {
        ResetSupport();
        await _inner.DisposeAsync().ConfigureAwait(false);
    }

    public void Dispose()
    {
        DisposeAsync().GetAwaiter().GetResult();
    }
}
