using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

namespace AudiAI.AI;

/// <summary>
/// Orchestrates the rule-based mechanic and the optional LLM refiner.
/// The rule engine always runs first; the LLM only rephrases if opted in and configured.
/// </summary>
public sealed class AiMechanicService : IAiMechanicService
{
    private readonly RuleBasedAiMechanic _rules;
    private readonly IAiMechanicRefiner? _refiner;

    public AiMechanicService(RuleBasedAiMechanic rules, IAiMechanicRefiner? refiner = null)
    {
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        _refiner = refiner;
    }

    public async Task<AiMechanicResult> AnalyzeAsync(
        AiMechanicRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var baseline = await _rules.AnalyzeAsync(request, cancellationToken).ConfigureAwait(false);

        if (!request.UseAiPhrasing || _refiner is null || !_refiner.IsConfigured)
        {
            return baseline;
        }

        try
        {
            var refined = await _refiner.RefineAsync(request, baseline, cancellationToken).ConfigureAwait(false);
            if (refined is not null)
            {
                return refined;
            }
        }
        catch
        {
            // Ignore refiner errors and fall back to baseline
        }

        // Refiner failed or returned null - return baseline with explanatory detail
        return baseline with
        {
            Detail = (baseline.Detail ?? "") +
                (string.IsNullOrEmpty(baseline.Detail) ? "" : " ") +
                "AI-formuleringen kunde inte användas; visar regelbaserat resultat."
        };
    }
}
