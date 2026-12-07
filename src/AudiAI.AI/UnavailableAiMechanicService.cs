using AudiAI.Core.Abstractions;

namespace AudiAI.AI;

/// <summary>
/// Honest placeholder: no provider is configured in this phase, so the service refuses to
/// produce advice rather than inventing a diagnosis.
/// </summary>
public sealed class UnavailableAiMechanicService : IAiMechanicService
{
    public Task<AiMechanicResult> AnalyzeAsync(
        AiMechanicRequest request,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new AiMechanicResult(
            Available: false,
            Summary: "AI-mekanikern är inte aktiverad i denna fas.",
            Detail: "Ingen AI-leverantör är konfigurerad. Analys implementeras i fas 7."));
    }
}
