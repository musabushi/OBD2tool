using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

namespace AudiAI.AI.Rules;

internal sealed record RuleEngineOutput(
    IReadOnlyList<AiHypothesis> Hypotheses,
    IReadOnlyList<string> Observations);

/// <summary>
/// Deterministic rule engine. It only uses codes and values that are present in the request
/// and can never invent a value, a code or a cause.
/// </summary>
internal sealed class DiagnosticRuleEngine
{
    private sealed record CandidateResult(
        string IdSuffix,
        string Title,
        int Score,
        AiHypothesisStrength Strength,
        string Reasoning,
        IReadOnlyList<string> Evidence,
        IReadOnlyList<string> NextChecks);

    private sealed record RuleContext(SnapshotView View, IReadOnlyList<DtcRecord> Dtcs);

    public RuleEngineOutput Evaluate(AiMechanicRequest request)
    {
        var view = new SnapshotView(request.LiveData);
        var dtcs = request.Dtcs
            .Where(d => !string.IsNullOrWhiteSpace(d.Code))
            .Select(d => d with { Code = d.Code.Trim().ToUpperInvariant() })
            .ToList();

        var hypotheses = new List<AiHypothesis>();
        var observations = new List<string>();
        var context = new RuleContext(view, dtcs);

        EvaluateMisfire(context, hypotheses);

        hypotheses.Sort((left, right) =>
        {
            var byStrength = left.Strength.CompareTo(right.Strength);
            return byStrength != 0
                ? byStrength
                : string.CompareOrdinal(left.Id, right.Id);
        });

        return new RuleEngineOutput(hypotheses, observations);
    }

    private static void EvaluateMisfire(RuleContext context, List<AiHypothesis> hypotheses)
    {
        var dtcs = context.Dtcs.Where(d => IsMisfire(d.Code)).ToList();
        if (dtcs.Count == 0)
        {
            return;
        }

        var codes = dtcs
            .Select(d => d.Code)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToList();
        var cylinderCode = codes.FirstOrDefault(code => code is "P0301" or "P0302" or "P0303" or "P0304");

        var candidates = new List<CandidateResult>
        {
            EvaluateVacuumLeakAtMisfire(context.View),
            EvaluateIgnition(context.View, cylinderCode),
            EvaluateFuelDeliveryAtMisfire(context.View)
        };

        AddFamily(hypotheses, "misfire", dtcs, codes, candidates);
    }

    private static CandidateResult EvaluateVacuumLeakAtMisfire(SnapshotView view)
    {
        var score = 0;
        var evidence = new List<string>();

        if (view.Value(SensorKeys.LongTrim) is double longTrim && longTrim >= RuleThresholds.LeanTrimPercent)
        {
            score++;
            evidence.Add($"Långtidsbränsletrim {SnapshotView.Format(longTrim)} %");
        }

        if (view.Value(SensorKeys.ShortTrim) is double shortTrim && shortTrim >= RuleThresholds.LeanTrimPercent)
        {
            score++;
            evidence.Add($"Korttidsbränsletrim {SnapshotView.Format(shortTrim)} %");
        }

        var reasoning = score > 0
            ? "Förhöjt bränsletrim vid misständning talar för tjuvluft – otät luft efter luftmassemätaren."
            : "Bränsletrimmet är inte förhöjt, vilket gör tjuvluft mindre sannolikt.";

        return new CandidateResult(
            "vacuum-leak",
            "Tjuvluft",
            score,
            StandardStrength(score),
            reasoning,
            evidence,
            ["Kontrollera vakuumslangar och insugspackning.", "Kontrollera vevhusventilationen."]);
    }

    private static CandidateResult EvaluateIgnition(SnapshotView view, string? cylinderCode)
    {
        var score = 0;
        var evidence = new List<string>();

        if (cylinderCode is not null)
        {
            score += 2;
            evidence.Add($"Cylinderspecifik felkod {cylinderCode}");
        }

        if (view.Value(SensorKeys.LongTrim) is double longTrim
            && view.Value(SensorKeys.ShortTrim) is double shortTrim
            && Math.Abs(longTrim) < RuleThresholds.LeanTrimPercent
            && Math.Abs(shortTrim) < RuleThresholds.LeanTrimPercent)
        {
            score++;
            evidence.Add($"Bränsletrim inom normalt område ({SnapshotView.Format(longTrim)} % / {SnapshotView.Format(shortTrim)} %)");
        }

        var reasoning = score > 0
            ? "Tändningsrelaterade orsaker (stift, spolar, kablage) matchar misständningen bättre än bränsleblandningen."
            : "Varken cylinderspecifik kod eller avvikande bränsletrim stärker tändningshypotesen.";

        return new CandidateResult(
            "ignition",
            "Tändning (stift eller spolar)",
            score,
            StandardStrength(score),
            reasoning,
            evidence,
            ["Kontrollera tändstift och tändspolar.", "Kontrollera kablage och kontaktdon till tändningen."]);
    }

    private static CandidateResult EvaluateFuelDeliveryAtMisfire(SnapshotView view)
    {
        var score = 0;
        var evidence = new List<string>();

        if (view.Value(SensorKeys.LongTrim) is double longTrim
            && longTrim >= RuleThresholds.StrongLeanTrimPercent)
        {
            score++;
            evidence.Add($"Långtidsbränsletrim {SnapshotView.Format(longTrim)} %");
        }

        if (view.Value(SensorKeys.Load) is double load && load >= RuleThresholds.HighLoadPercent)
        {
            score++;
            evidence.Add($"Motorbelastning {SnapshotView.Format(load)} %");
        }

        var reasoning = score > 0
            ? "Högt bränsletrim och/eller hög belastning gör att bränsletillförseln inte kan uteslutas."
            : "Bränsletryck och belastning ger inget stöd för bränsletillförseln just nu.";

        return new CandidateResult(
            "fuel-delivery",
            "Bränsletillförsel",
            score,
            StandardStrength(score),
            reasoning,
            evidence,
            ["Kontrollera bränsletryck och bränslefilter.", "Kontrollera spridare och bränslepump."]);
    }

    private static void AddFamily(
        List<AiHypothesis> hypotheses,
        string familyPrefix,
        IReadOnlyList<DtcRecord> dtcs,
        IReadOnlyList<string> codes,
        IReadOnlyList<CandidateResult> candidates)
    {
        var codeEvidence = dtcs
            .Select(dtc => $"{dtc.Code} ({StatusLabel(dtc.Status)})")
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var kept = candidates.Where(candidate => candidate.Score > 0).ToList();
        if (kept.Count == 0)
        {
            var first = candidates[0];
            kept.Add(first with { Score = 0, Strength = AiHypothesisStrength.Weak });
        }

        foreach (var candidate in kept)
        {
            hypotheses.Add(new AiHypothesis
            {
                Id = $"{familyPrefix}.{candidate.IdSuffix}",
                Title = candidate.Title,
                Strength = candidate.Strength,
                Reasoning = candidate.Reasoning,
                Evidence = codeEvidence.Concat(candidate.Evidence).ToList(),
                NextChecks = candidate.NextChecks,
                RelatedCodes = codes
            });
        }
    }

    private static AiHypothesisStrength StandardStrength(int score) => score switch
    {
        >= 2 => AiHypothesisStrength.Strong,
        1 => AiHypothesisStrength.Possible,
        _ => AiHypothesisStrength.Weak
    };

    private static string StatusLabel(DtcStatus status) => status switch
    {
        DtcStatus.Stored => "lagrad",
        DtcStatus.Pending => "väntande",
        DtcStatus.Permanent => "permanent",
        _ => "okänd"
    };

    private static bool IsMisfire(string code) =>
        code is "P0300" or "P0301" or "P0302" or "P0303" or "P0304";
}
