namespace AudiAI.Core.Models;

/// <summary>How strongly the evidence supports a hypothesis. Never a percentage.</summary>
public enum AiHypothesisStrength
{
    Strong = 0,
    Possible = 1,
    Weak = 2
}

/// <summary>
/// One ranked hypothesis produced by the deterministic rule engine. The LLM may rephrase it,
/// but never change its strength, evidence or related codes.
/// </summary>
public sealed record AiHypothesis
{
    /// <summary>Stable rule id, for example <c>misfire.vacuum-leak</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Swedish title.</summary>
    public required string Title { get; init; }

    public AiHypothesisStrength Strength { get; init; }

    /// <summary>Why this hypothesis is ranked as it is, in plain Swedish.</summary>
    public required string Reasoning { get; init; }

    /// <summary>Exact DTCs and values that were used. Only values present in the request.</summary>
    public IReadOnlyList<string> Evidence { get; init; } = Array.Empty<string>();

    /// <summary>Manual checks for the driver. Never vehicle commands.</summary>
    public IReadOnlyList<string> NextChecks { get; init; } = Array.Empty<string>();

    /// <summary>Only codes that were present in the analysed request.</summary>
    public IReadOnlyList<string> RelatedCodes { get; init; } = Array.Empty<string>();

    public string StrengthLabel => Strength switch
    {
        AiHypothesisStrength.Strong => "STARK",
        AiHypothesisStrength.Possible => "MÖJLIG",
        _ => "SVAG"
    };
}
