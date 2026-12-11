using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests;

public sealed class AiMechanicModelTests
{
    [Fact]
    public void Hypothesis_StrengthLabel_IsSwedish()
    {
        var hypothesis = new AiHypothesis
        {
            Id = "misfire.vacuum-leak",
            Title = "Tjuvluft",
            Strength = AiHypothesisStrength.Strong,
            Reasoning = "Positivt bränsletrim."
        };

        Assert.Equal("STARK", hypothesis.StrengthLabel);
        Assert.Empty(hypothesis.Evidence);
        Assert.Empty(hypothesis.RelatedCodes);
    }

    [Fact]
    public void MechanicResult_DefaultsToLocalProvider()
    {
        var result = new AiMechanicResult(true, "Klar");

        Assert.Equal("lokal regelmotor", result.Provider);
        Assert.Null(result.Hypotheses);
    }

    [Fact]
    public void MechanicRequest_AiPhrasingIsOffByDefault()
    {
        var request = new AiMechanicRequest { Vehicle = AudiA3_8P_Bgu.Create() };

        Assert.False(request.UseAiPhrasing);
    }
}
