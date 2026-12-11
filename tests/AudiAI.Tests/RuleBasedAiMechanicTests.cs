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
}
