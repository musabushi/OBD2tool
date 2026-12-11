using AudiAI.AI;
using AudiAI.AI.Rules;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests;

public sealed class RuleBasedAiMechanicTests
{
    private static AiMechanicRequest Request(
        IEnumerable<DtcRecord> dtcs, params SensorReading[] readings) => new()
    {
        Vehicle = AudiA3_8P_Bgu.Create(),
        Dtcs = dtcs.ToList(),
        LiveData = readings
    };

    private static DtcRecord Dtc(string code) => new() { Code = code };

    private static SensorReading Reading(string key, double value, string unit = "%") =>
        new() { Key = key, Value = value, Unit = unit };

    [Fact]
    public async Task Misfire_WithLeanTrim_PrefersVacuumLeak()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request(
            [Dtc("P0300")],
            Reading(SensorKeys.LongTrim, 18.0),
            Reading(SensorKeys.ShortTrim, 12.0)));

        Assert.NotNull(result.Hypotheses);
        var vacuum = Assert.Single(result.Hypotheses!, h => h.Id == "misfire.vacuum-leak");
        Assert.Equal(AiHypothesisStrength.Strong, vacuum.Strength);
        Assert.Contains("P0300", vacuum.RelatedCodes);
        Assert.Contains(vacuum.Evidence, e => e.Contains("18,0", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Misfire_WithNormalTrim_KeepsIgnitionPossible()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request(
            [Dtc("P0300")],
            Reading(SensorKeys.LongTrim, 2.0),
            Reading(SensorKeys.ShortTrim, 1.0)));

        Assert.NotNull(result.Hypotheses);
        var ignition = Assert.Single(result.Hypotheses!, h => h.Id == "misfire.ignition");
        Assert.Equal(AiHypothesisStrength.Possible, ignition.Strength);
    }

    [Fact]
    public async Task Misfire_CylinderCode_StrengthensIgnition()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request(
            [Dtc("P0301")],
            Reading(SensorKeys.LongTrim, 2.0),
            Reading(SensorKeys.ShortTrim, 1.0)));

        Assert.NotNull(result.Hypotheses);
        var ignition = Assert.Single(result.Hypotheses!, h => h.Id == "misfire.ignition");
        Assert.Equal(AiHypothesisStrength.Strong, ignition.Strength);
        Assert.Contains("P0301", ignition.RelatedCodes);
    }

    [Fact]
    public async Task Lean_WithHighTrim_PrefersVacuumLeak()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request(
            [Dtc("P0171")],
            Reading(SensorKeys.LongTrim, 20.0),
            Reading(SensorKeys.ShortTrim, 12.0)));

        Assert.NotNull(result.Hypotheses);
        var vacuum = Assert.Single(result.Hypotheses!, h => h.Id == "lean.vacuum-leak");
        Assert.Equal(AiHypothesisStrength.Strong, vacuum.Strength);
        Assert.Contains("P0171", vacuum.RelatedCodes);
    }

    [Fact]
    public async Task Catalyst_WithoutLiveData_OffersAgingAsPossible()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request([Dtc("P0420")]));

        Assert.NotNull(result.Hypotheses);
        var aging = Assert.Single(result.Hypotheses!);
        Assert.Equal("catalyst.aging", aging.Id);
        Assert.Equal(AiHypothesisStrength.Possible, aging.Strength);
    }

    [Fact]
    public async Task Thermostat_WithColdCoolant_IsStrong()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request(
            [Dtc("P0128")],
            Reading(SensorKeys.Coolant, 55.0, "°C")));

        Assert.NotNull(result.Hypotheses);
        var thermostat = Assert.Single(result.Hypotheses!, h => h.Id == "coolant.thermostat");
        Assert.Equal(AiHypothesisStrength.Strong, thermostat.Strength);
    }

    [Fact]
    public async Task Thermostat_WithoutCoolant_IsWeakAndReportsMissingEvidence()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request([Dtc("P0128")]));

        Assert.NotNull(result.Hypotheses);
        var thermostat = Assert.Single(result.Hypotheses!, h => h.Id == "coolant.thermostat");
        Assert.Equal(AiHypothesisStrength.Weak, thermostat.Strength);
        Assert.Contains(result.Observations!, o => o.Contains("Kylvätsketemperatur", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UnknownCode_GetsGenericHonestHypothesis()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request([Dtc("P1234")]));

        Assert.NotNull(result.Hypotheses);
        var generic = Assert.Single(result.Hypotheses!);
        Assert.Equal("generic.P1234", generic.Id);
        Assert.Equal(AiHypothesisStrength.Weak, generic.Strength);
        Assert.Contains("P1234", generic.Title, StringComparison.Ordinal);
        Assert.All(generic.RelatedCodes, code => Assert.Equal("P1234", code));
    }

    [Fact]
    public async Task Hypotheses_NeverReferenceCodesOutsideRequest()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request(
            [Dtc("P0171")],
            Reading(SensorKeys.LongTrim, 20.0),
            Reading(SensorKeys.ShortTrim, 12.0)));

        Assert.NotNull(result.Hypotheses);
        Assert.All(result.Hypotheses!,
            h => Assert.All(h.RelatedCodes, code => Assert.Equal("P0171", code)));
    }

    [Fact]
    public async Task NoDtcs_WithLowBattery_ReportsObservationNotHypothesis()
    {
        var result = await new RuleBasedAiMechanic().AnalyzeAsync(Request(
            [],
            Reading(SensorKeys.Battery, 11.5, "V")));

        Assert.NotNull(result.Hypotheses);
        Assert.Empty(result.Hypotheses!);
        Assert.Contains(result.Observations!, o => o.Contains("11,5", StringComparison.Ordinal));
    }
}
