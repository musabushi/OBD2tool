using AudiAI.AI.Rules;
using AudiAI.Core.Abstractions;

namespace AudiAI.AI;

/// <summary>
/// Offline, deterministic AI mechanic. It analyses only the vehicle, codes and live values in
/// the request and never emits vehicle commands or invents data.
/// </summary>
public sealed class RuleBasedAiMechanic : IAiMechanicService
{
    private readonly DiagnosticRuleEngine _engine = new();

    public Task<AiMechanicResult> AnalyzeAsync(
        AiMechanicRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var output = _engine.Evaluate(request);
        var summary = request.Dtcs.Count == 0
            ? "Inga felkoder rapporterade."
            : $"{output.Hypotheses.Count} hypotes(er) rangordnade efter bevis.";

        var result = new AiMechanicResult(
            Available: true,
            Summary: summary,
            Detail: "Hypoteser – inte fastställd diagnos. Inga kommandon skickas till bilen.",
            Hypotheses: output.Hypotheses,
            Provider: "lokal regelmotor",
            Observations: output.Observations);

        return Task.FromResult(result);
    }
}
