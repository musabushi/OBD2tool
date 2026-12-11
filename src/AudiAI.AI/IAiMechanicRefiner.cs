using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

namespace AudiAI.AI;

/// <summary>
/// Interface for an AI provider that refines the rule engine's output.
/// It only rephrases; it never adds new hypotheses or changes strength/evidence.
/// </summary>
public interface IAiMechanicRefiner
{
    bool IsConfigured { get; }

    Task<AiMechanicResult?> RefineAsync(
        AiMechanicRequest request,
        AiMechanicResult baseline,
        CancellationToken cancellationToken = default);
}
