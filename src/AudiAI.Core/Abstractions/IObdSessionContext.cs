namespace AudiAI.Core.Abstractions;

/// <summary>
/// Optional identity of the diagnostic session currently used by an OBD client.
/// Support information is valid only while this identity remains unchanged.
/// </summary>
public interface IObdSessionContext
{
    /// <summary>The open session identity, or null when no session is attached.</summary>
    Guid? SessionId { get; }
}
