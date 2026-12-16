using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// <see cref="IOBDIIClient"/> som kopplar OBD-II-trafik till den redan öppnade
/// diagnostiksessionen. Klienten öppnar aldrig en ny session och skapar aldrig
/// en anslutning till bilen: den ansluter bara till en session som användaren
/// redan öppnat via gränssnittsvyn.
/// </summary>
public sealed class SessionObdIIClient : IOBDIIClient, IObdSessionContext
{
    private readonly IDiagnosticSessionManager _sessions;
    private string? _interfaceId;
    private volatile bool _isOpen;

    public SessionObdIIClient(IDiagnosticSessionManager sessions)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
    }

    /// <summary>True när en redan öppnad session hittades vid senaste <see cref="OpenAsync"/>.</summary>
    public bool IsOpen => _isOpen;

    public Guid? SessionId => _isOpen && _interfaceId is { } id
        ? _sessions.TryGetOpenSession(id)?.Id
        : null;

    /// <summary>Identifierar den öppna sessionen. Öppnar ingen ny anslutning.</summary>
    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        var interfaces = await _sessions
            .GetAvailableInterfaces(cancellationToken)
            .ConfigureAwait(false);

        foreach (var descriptor in interfaces)
        {
            if (await _sessions.TryGetSessionIsOpen(descriptor.Id, cancellationToken).ConfigureAwait(false))
            {
                _interfaceId = descriptor.Id;
                _isOpen = true;
                return;
            }
        }

        _interfaceId = null;
        _isOpen = false;
    }

    /// <summary>Släpper bara kopplingen till sessionen; själva sessionen ägs av sessionshanteraren.</summary>
    public Task CloseAsync(CancellationToken cancellationToken = default)
    {
        _interfaceId = null;
        _isOpen = false;
        return Task.CompletedTask;
    }

    public async Task<ObdIIResult> SendRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var interfaceId = _interfaceId;
        if (!_isOpen || interfaceId is null)
        {
            return ObdIIResult.Failed("Ingen öppen session. Anslut via Gränssnitt först.");
        }

        try
        {
            var result = await _sessions
                .SendObdRequestAsync(interfaceId, request, timeout, cancellationToken)
                .ConfigureAwait(false);

            if (!result.Success && result.Message.Contains("not open", StringComparison.OrdinalIgnoreCase))
            {
                // Sessionen dog under förfrågan; rapportera ärligt att den inte längre är öppen.
                _isOpen = false;
                _interfaceId = null;
            }

            return result;
        }
        catch (Exception ex)
        {
            return ObdIIResult.Failed($"OBD-II-förfrågan misslyckades: {ex.Message}");
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
