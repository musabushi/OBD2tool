namespace AudiAI.Core.Models;

/// <summary>
/// Outcome of one read-only vehicle read. <see cref="Live"/> is the only status that carries
/// a value; every other status means "no fresh value exists" so a stale one can never be shown.
/// </summary>
public enum ReadingStatus
{
    /// <summary>A fresh answer from the vehicle exists.</summary>
    Live,

    /// <summary>No diagnostic session is open; nothing was sent to the vehicle.</summary>
    Disconnected,

    /// <summary>The ECU answered negatively (the PID/mode is not supported).</summary>
    Unsupported,

    /// <summary>Timeout or another communication error.</summary>
    Error,

    /// <summary>The transport completed the receive attempt without a response.</summary>
    NoResponse
}
