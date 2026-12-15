using AudiAI.Core.Models;

namespace AudiAI.Core.Abstractions;

/// <summary>Optional identification capability on an explicitly opened KWP2000 route.</summary>
public interface IKwpIdentificationSession : IDiagnosticSession
{
    Task<KwpIdentificationResult> ReadIdentificationAsync(CancellationToken cancellationToken = default);
}
