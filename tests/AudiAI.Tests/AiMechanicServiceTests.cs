using AudiAI.AI;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests;

public sealed class AiMechanicServiceTests
{
    [Fact]
    public async Task Analyze_WithoutAiPhrasing_ReturnsRuleResult()
    {
        var refiner = new FakeRefiner { Result = new AiMechanicResult(true, "AI", Provider: "AI-formulering") };
        var service = new AiMechanicService(new RuleBasedAiMechanic(), refiner);
        var request = new AiMechanicRequest
        {
            Vehicle = AudiA3_8P_Bgu.Create(),
            Dtcs = [new DtcRecord { Code = "P0300" }]
        };

        var result = await service.AnalyzeAsync(request);

        Assert.Equal("lokal regelmotor", result.Provider);
        Assert.Null(refiner.LastRequest);
    }

    [Fact]
    public async Task Analyze_WithAiPhrasing_UsesRefiner()
    {
        var refiner = new FakeRefiner { Result = new AiMechanicResult(true, "AI", Provider: "AI-formulering") };
        var service = new AiMechanicService(new RuleBasedAiMechanic(), refiner);
        var request = new AiMechanicRequest
        {
            Vehicle = AudiA3_8P_Bgu.Create(),
            Dtcs = [new DtcRecord { Code = "P0300" }],
            UseAiPhrasing = true
        };

        var result = await service.AnalyzeAsync(request);

        Assert.Equal("AI-formulering", result.Provider);
        Assert.NotNull(refiner.LastRequest);
    }

    [Fact]
    public async Task Analyze_RefinerFails_ReturnsBaseline()
    {
        var refiner = new FakeRefiner { Result = null };
        var service = new AiMechanicService(new RuleBasedAiMechanic(), refiner);
        var request = new AiMechanicRequest
        {
            Vehicle = AudiA3_8P_Bgu.Create(),
            Dtcs = [new DtcRecord { Code = "P0300" }],
            UseAiPhrasing = true
        };

        var result = await service.AnalyzeAsync(request);

        Assert.Equal("lokal regelmotor", result.Provider);
        Assert.Contains("AI-formuleringen kunde inte användas", result.Detail ?? "", StringComparison.Ordinal);
    }
}
