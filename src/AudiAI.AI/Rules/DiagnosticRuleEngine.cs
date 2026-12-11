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
        EvaluateLean(context, hypotheses);
        EvaluateCatalyst(context, hypotheses);
        EvaluateCoolant(context, hypotheses);
        EvaluateIntakeAir(context, hypotheses);
        EvaluateEvap(context, hypotheses);
        EvaluateIdle(context, hypotheses);
        AddGenericFallback(context, hypotheses);
        AddObservations(context, observations, request);

        hypotheses.Sort((left, right) =>
        {
            var byStrength = left.Strength.CompareTo(right.Strength);
            return byStrength != 0
                ? byStrength
                : string.CompareOrdinal(left.Id, right.Id);
        });

        return new RuleEngineOutput(hypotheses, observations.Distinct(StringComparer.Ordinal).ToList());
    }

    private static void EvaluateMisfire(RuleContext context, List<AiHypothesis> hypotheses)
    {
        var dtcs = context.Dtcs.Where(d => IsMisfire(d.Code)).ToList();
        if (dtcs.Count == 0)
        {
            return;
        }

        var codes = DistinctCodes(dtcs);
        var cylinderCode = codes.FirstOrDefault(code => code is "P0301" or "P0302" or "P0303" or "P0304");

        AddFamily(
            hypotheses,
            "misfire",
            dtcs,
            codes,
            [
                EvaluateVacuumLeakAtMisfire(context.View),
                EvaluateIgnition(context.View, cylinderCode),
                EvaluateFuelDeliveryAtMisfire(context.View)
            ]);
    }

    private static void EvaluateLean(RuleContext context, List<AiHypothesis> hypotheses)
    {
        var dtcs = context.Dtcs.Where(d => IsLean(d.Code)).ToList();
        if (dtcs.Count == 0)
        {
            return;
        }

        var codes = DistinctCodes(dtcs);
        AddFamily(
            hypotheses,
            "lean",
            dtcs,
            codes,
            [
                EvaluateLeanVacuumLeak(context.View),
                EvaluateMaf(context.View),
                EvaluateLeanFuelDelivery(context.View)
            ]);
    }

    private static void EvaluateCatalyst(RuleContext context, List<AiHypothesis> hypotheses)
    {
        var dtcs = context.Dtcs.Where(d => IsCatalyst(d.Code)).ToList();
        if (dtcs.Count == 0)
        {
            return;
        }

        AddFamily(
            hypotheses,
            "catalyst",
            dtcs,
            DistinctCodes(dtcs),
            [
                EvaluateCatalystAging(context.View),
                EvaluateCatalystExhaustLeak()
            ]);
    }

    private static void EvaluateCoolant(RuleContext context, List<AiHypothesis> hypotheses)
    {
        var dtcs = context.Dtcs.Where(d => d.Code == "P0128").ToList();
        if (dtcs.Count == 0)
        {
            return;
        }

        AddFamily(
            hypotheses,
            "coolant",
            dtcs,
            DistinctCodes(dtcs),
            [
                EvaluateThermostat(context.View),
                EvaluateCoolantSensor()
            ]);
    }

    private static void EvaluateIntakeAir(RuleContext context, List<AiHypothesis> hypotheses)
    {
        var dtcs = context.Dtcs.Where(d => IsIntakeAir(d.Code)).ToList();
        if (dtcs.Count == 0)
        {
            return;
        }

        AddFamily(
            hypotheses,
            "iat",
            dtcs,
            DistinctCodes(dtcs),
            [EvaluateIntakeAirSensor(context.View)]);
    }

    private static void EvaluateEvap(RuleContext context, List<AiHypothesis> hypotheses)
    {
        var dtcs = context.Dtcs.Where(d => IsEvap(d.Code)).ToList();
        if (dtcs.Count == 0)
        {
            return;
        }

        AddFamily(
            hypotheses,
            "evap",
            dtcs,
            DistinctCodes(dtcs),
            [
                EvaluateGasCap(),
                EvaluatePurgeValve(),
                EvaluateEvapHose()
            ]);
    }

    private static void EvaluateIdle(RuleContext context, List<AiHypothesis> hypotheses)
    {
        var dtcs = context.Dtcs.Where(d => d.Code == "P0507").ToList();
        if (dtcs.Count == 0)
        {
            return;
        }

        AddFamily(
            hypotheses,
            "idle",
            dtcs,
            DistinctCodes(dtcs),
            [
                EvaluateIdleVacuumLeak(context.View),
                EvaluateThrottleBody()
            ]);
    }

    private static CandidateResult EvaluateVacuumLeakAtMisfire(SnapshotView view)
    {
        var (score, evidence) = ScoreLeanTrim(view);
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

        if (IsTrimWithinNormalRange(view))
        {
            score++;
            evidence.Add($"Bränsletrim inom normalt område ({SnapshotView.Format(view.Value(SensorKeys.LongTrim)!.Value)} % / {SnapshotView.Format(view.Value(SensorKeys.ShortTrim)!.Value)} %)");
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
        var (score, evidence) = ScoreFuelDelivery(view);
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

    private static CandidateResult EvaluateLeanVacuumLeak(SnapshotView view)
    {
        var (score, evidence) = ScoreLeanTrim(view);
        var reasoning = score > 0
            ? "Mager blandning med förhöjt bränsletrim är det klassiska tecknet på tjuvluft."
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

    private static CandidateResult EvaluateMaf(SnapshotView view)
    {
        var score = 0;
        var evidence = new List<string>();

        if (view.Value(SensorKeys.LongTrim) is double longTrim
            && longTrim >= RuleThresholds.LeanTrimPercent)
        {
            score++;
            evidence.Add($"Långtidsbränsletrim {SnapshotView.Format(longTrim)} %");
        }
        else if (view.Value(SensorKeys.ShortTrim) is double shortTrim
            && shortTrim >= RuleThresholds.LeanTrimPercent)
        {
            score++;
            evidence.Add($"Korttidsbränsletrim {SnapshotView.Format(shortTrim)} %");
        }

        if (view.Has(SensorKeys.Maf))
        {
            score++;
            evidence.Add($"Luftmassemätare {SnapshotView.Format(view.Value(SensorKeys.Maf)!.Value)} g/s");
        }

        var reasoning = score > 0
            ? "En felaktig luftmassemätare kan ge mager blandning som liknar tjuvluft."
            : "Det finns inget underlag som pekar på luftmassemätaren.";

        return new CandidateResult(
            "maf",
            "Luftmassemätare",
            score,
            CappedStrength(score),
            reasoning,
            evidence,
            ["Jämför luftmassemätarens värde med förväntat vid tomgång.", "Kontrollera kontaktdon och slangar till luftmassemätaren."]);
    }

    private static CandidateResult EvaluateLeanFuelDelivery(SnapshotView view)
    {
        var (score, evidence) = ScoreFuelDelivery(view);
        var reasoning = score > 0
            ? "Högt bränsletrim och/eller hög belastning gör att bränsletillförseln inte kan uteslutas."
            : "Bränsletryck och belastning ger inget stöd för bränsletillförseln just nu.";

        return new CandidateResult(
            "fuel-delivery",
            "Bränsletillförsel",
            score,
            CappedStrength(score),
            reasoning,
            evidence,
            ["Kontrollera bränsletryck och bränslefilter.", "Kontrollera spridare och bränslepump."]);
    }

    private static CandidateResult EvaluateCatalystAging(SnapshotView view)
    {
        var score = 1;
        var evidence = new List<string>();

        if (view.Has(SensorKeys.O2Downstream))
        {
            score++;
            evidence.Add($"Bakre lambdasond {SnapshotView.Format(view.Value(SensorKeys.O2Downstream)!.Value)} V");
        }

        return new CandidateResult(
            "aging",
            "Åldrad katalysator",
            score,
            StandardStrength(score),
            "Katalysatorns omvandlingsförmåga kan vara nedsatt; posten är en hypotes, inte en mätning.",
            evidence,
            ["Kontrollera avgasläckage före katalysatorn.", "Jämför främre och bakre lambdasondens signal."]);
    }

    private static CandidateResult EvaluateCatalystExhaustLeak() => new(
        "exhaust-leak",
        "Avgasläckage",
        0,
        AiHypothesisStrength.Weak,
        "Ett avgasläckage kan ge samma felkod, men inget i underlaget stärker det just nu.",
        Array.Empty<string>(),
        ["Kontrollera avgasrör och packningar före katalysatorn."]);

    private static CandidateResult EvaluateThermostat(SnapshotView view)
    {
        var score = 0;
        var evidence = new List<string>();

        if (view.Value(SensorKeys.Coolant) is double coolant)
        {
            score++;
            evidence.Add($"Kylvätsketemperatur {SnapshotView.Format(coolant)} °C");

            if (coolant < RuleThresholds.ColdCoolantCelsius)
            {
                score += 2;
            }
        }

        var reasoning = score >= 2
            ? "Kylvätskan når inte arbetstemperatur, vilket typiskt pekar på en termostat som står öppen."
            : "Det finns inte tillräckligt med kylvätskedata för att bedöma termostaten.";

        return new CandidateResult(
            "thermostat",
            "Termostat",
            score,
            StandardStrength(score),
            reasoning,
            evidence,
            ["Kontrollera att kylvätskan når arbetstemperatur efter en körning.", "Kontrollera termostat och kylvätskenivå."]);
    }

    private static CandidateResult EvaluateCoolantSensor() => new(
        "sensor",
        "Kylvätskegivare",
        0,
        AiHypothesisStrength.Weak,
        "En felaktig givare kan ge samma kod, men inget i underlaget stärker det just nu.",
        Array.Empty<string>(),
        ["Jämför givarens värde med en oberoende temperaturmätning."]);

    private static CandidateResult EvaluateIntakeAirSensor(SnapshotView view)
    {
        var score = 0;
        var evidence = new List<string>();

        if (view.Value(SensorKeys.IntakeAir) is double intakeAir)
        {
            score++;
            evidence.Add($"Insugslufttemperatur {SnapshotView.Format(intakeAir)} °C");

            if (intakeAir is < RuleThresholds.LowIatCelsius or > RuleThresholds.HighIatCelsius)
            {
                score++;
            }
        }

        var reasoning = score > 0
            ? "Insugslufttemperaturen kan vara orimlig och peka på givare eller kablage."
            : "Det finns inget underlag som pekar på insugsluftgivaren.";

        return new CandidateResult(
            "sensor-circuit",
            "Insugsluftgivare eller kablage",
            score,
            StandardStrength(score),
            reasoning,
            evidence,
            ["Kontrollera givarens värde kall och varm.", "Kontrollera kablage och kontaktdon."]);
    }

    private static CandidateResult EvaluateGasCap() => new(
        "gas-cap",
        "Tanklock",
        1,
        AiHypothesisStrength.Possible,
        "Ett otätt tanklock är en vanlig och enkel orsak till EVAP-koder.",
        Array.Empty<string>(),
        ["Kontrollera att tanklocket sitter korrekt och är tätt.", "Kontrollera tanklocket för skador."]);

    private static CandidateResult EvaluatePurgeValve() => new(
        "purge-valve",
        "Purge-ventil",
        0,
        AiHypothesisStrength.Weak,
        "En kärvande purge-ventil kan ge EVAP-koder, men inget i underlaget stärker det just nu.",
        Array.Empty<string>(),
        ["Kontrollera purge-ventilens funktion enligt verkstadslitteraturen."]);

    private static CandidateResult EvaluateEvapHose() => new(
        "hose-leak",
        "EVAP-slangar",
        0,
        AiHypothesisStrength.Weak,
        "En otät EVAP-slang kan ge samma kod, men inget i underlaget stärker det just nu.",
        Array.Empty<string>(),
        ["Kontrollera EVAP-slangar och anslutningar visuellt."]);

    private static CandidateResult EvaluateIdleVacuumLeak(SnapshotView view)
    {
        var (score, evidence) = ScoreLeanTrim(view);
        var reasoning = score > 0
            ? "Förhöjt bränsletrim vid hög tomgång talar för tjuvluft."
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

    private static CandidateResult EvaluateThrottleBody() => new(
        "throttle-body",
        "Gasspjäll",
        0,
        AiHypothesisStrength.Weak,
        "Ett smutsigt gasspjäll kan ge hög tomgång, men inget i underlaget stärker det just nu.",
        Array.Empty<string>(),
        ["Kontrollera gasspjället enligt verkstadslitteraturen."]);

    private static void AddGenericFallback(RuleContext context, List<AiHypothesis> hypotheses)
    {
        foreach (var dtc in context.Dtcs.Where(dtc => !IsKnownFamily(dtc.Code)))
        {
            var description = DiagnosticKnowledgeBase.Describe(dtc.Code) ?? "okänd kod";
            hypotheses.Add(new AiHypothesis
            {
                Id = $"generic.{dtc.Code}",
                Title = $"{dtc.Code} – {description}",
                Strength = AiHypothesisStrength.Weak,
                Reasoning = "Det finns ingen specifik regel för den här koden ännu. Posten är generisk och påstår ingen orsak.",
                Evidence = [$"{dtc.Code} ({StatusLabel(dtc.Status)})"],
                NextChecks =
                [
                    "Läs frysta data för koden.",
                    "Kontrollera koden mot fordonets verkstadslitteratur."
                ],
                RelatedCodes = [dtc.Code]
            });
        }
    }

    private static void AddObservations(
        RuleContext context,
        List<string> observations,
        AiMechanicRequest request)
    {
        var view = context.View;

        if (request.LiveData.Count == 0)
        {
            observations.Add("Ingen livedata lästes; analysen bygger endast på felkoder.");
        }

        if (view.Value(SensorKeys.Battery) is double volts && volts < RuleThresholds.LowBatteryVolts)
        {
            observations.Add($"Låg styrdonsspänning: {SnapshotView.Format(volts)} V (under 11,8 V). Kontrollera batteri och laddning.");
        }

        if (view.Value(SensorKeys.Coolant) is double coolant
            && coolant < RuleThresholds.ColdCoolantCelsius
            && (view.Value(SensorKeys.Rpm) ?? 0) > 0)
        {
            observations.Add($"Kylvätskan är {SnapshotView.Format(coolant)} °C – motorn är inte varm; låt den nå arbetstemperatur före nästa analys.");
        }

        if (TrimForObservation(view) is double trim)
        {
            observations.Add($"Bränsletrimmet är {SnapshotView.Format(trim)} % – blandningen är inte inom normalt område.");
        }

        if (context.Dtcs.Any(dtc => dtc.Code == "P0128") && !view.Has(SensorKeys.Coolant))
        {
            observations.Add($"Underlag saknas: {SensorKeys.DisplayName(SensorKeys.Coolant)}.");
        }

        if (context.Dtcs.Any(dtc => IsIntakeAir(dtc.Code)) && !view.Has(SensorKeys.IntakeAir))
        {
            observations.Add($"Underlag saknas: {SensorKeys.DisplayName(SensorKeys.IntakeAir)}.");
        }

        if (context.Dtcs.Any(dtc => IsCatalyst(dtc.Code)) && !view.Has(SensorKeys.O2Downstream))
        {
            observations.Add($"Underlag saknas: {SensorKeys.DisplayName(SensorKeys.O2Downstream)}.");
        }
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

    private static (int Score, List<string> Evidence) ScoreLeanTrim(SnapshotView view)
    {
        var score = 0;
        var evidence = new List<string>();

        if (view.Value(SensorKeys.LongTrim) is double longTrim
            && longTrim >= RuleThresholds.LeanTrimPercent)
        {
            score++;
            evidence.Add($"Långtidsbränsletrim {SnapshotView.Format(longTrim)} %");
        }

        if (view.Value(SensorKeys.ShortTrim) is double shortTrim
            && shortTrim >= RuleThresholds.LeanTrimPercent)
        {
            score++;
            evidence.Add($"Korttidsbränsletrim {SnapshotView.Format(shortTrim)} %");
        }

        return (score, evidence);
    }

    private static (int Score, List<string> Evidence) ScoreFuelDelivery(SnapshotView view)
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

        return (score, evidence);
    }

    private static bool IsTrimWithinNormalRange(SnapshotView view) =>
        view.Value(SensorKeys.LongTrim) is double longTrim
        && view.Value(SensorKeys.ShortTrim) is double shortTrim
        && Math.Abs(longTrim) < RuleThresholds.LeanTrimPercent
        && Math.Abs(shortTrim) < RuleThresholds.LeanTrimPercent;

    private static double? TrimForObservation(SnapshotView view)
    {
        if (view.Value(SensorKeys.LongTrim) is double longTrim
            && Math.Abs(longTrim) >= RuleThresholds.LeanTrimPercent)
        {
            return longTrim;
        }

        if (view.Value(SensorKeys.ShortTrim) is double shortTrim
            && Math.Abs(shortTrim) >= RuleThresholds.LeanTrimPercent)
        {
            return shortTrim;
        }

        return null;
    }

    private static AiHypothesisStrength StandardStrength(int score) => score switch
    {
        >= 2 => AiHypothesisStrength.Strong,
        1 => AiHypothesisStrength.Possible,
        _ => AiHypothesisStrength.Weak
    };

    private static AiHypothesisStrength CappedStrength(int score) =>
        score >= 2 ? AiHypothesisStrength.Possible : AiHypothesisStrength.Weak;

    private static IReadOnlyList<string> DistinctCodes(IEnumerable<DtcRecord> dtcs) =>
        dtcs
            .Select(dtc => dtc.Code)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToList();

    private static string StatusLabel(DtcStatus status) => status switch
    {
        DtcStatus.Stored => "lagrad",
        DtcStatus.Pending => "väntande",
        DtcStatus.Permanent => "permanent",
        _ => "okänd"
    };

    private static bool IsMisfire(string code) =>
        code is "P0300" or "P0301" or "P0302" or "P0303" or "P0304";

    private static bool IsLean(string code) => code is "P0171" or "P0174";

    private static bool IsCatalyst(string code) => code is "P0420" or "P0430";

    private static bool IsIntakeAir(string code) => code is "P0112" or "P0113";

    private static bool IsEvap(string code) => code is "P0440" or "P0442" or "P0455";

    private static bool IsKnownFamily(string code) =>
        IsMisfire(code)
        || IsLean(code)
        || IsCatalyst(code)
        || IsIntakeAir(code)
        || IsEvap(code)
        || code is "P0128" or "P0507";
}
