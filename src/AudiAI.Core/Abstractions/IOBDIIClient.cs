namespace AudiAI.Core.ObdII;

/// <summary>Transport-independent OBD-II client. One implementation per transport (J2534 bridge, VAS TCP, ...).</summary>
public interface IOBDIIClient : IAsyncDisposable
{
    /// <summary>True when a channel is open and ready for OBD-II requests.</summary>
    bool IsOpen { get; }

    /// <summary>Opens the transport channel for OBD-II communication.</summary>
    Task OpenAsync(CancellationToken cancellationToken = default);

    /// <summary>Closes the transport channel.</summary>
    Task CloseAsync(CancellationToken cancellationToken = default);

    /// <summary>Sends an OBD-II request and returns the parsed response.</summary>
    /// <param name="timeout">Maximum time to wait for a response.</param>
    Task<ObdIIResult> SendRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);
}
