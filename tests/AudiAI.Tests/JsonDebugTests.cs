using System.Text.Json;
using Xunit;

namespace AudiAI.Tests;

public sealed class JsonDebugTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private sealed record LlmResponse(
        string? Summary,
        IReadOnlyList<LlmHypothesis>? Hypotheses);

    private sealed record LlmHypothesis(
        string Id,
        string? Reasoning,
        IReadOnlyList<string>? NextChecks);

    [Fact]
    public void Deserialize_LlmResponse_Works()
    {
        var json = "{\"summary\":\"Ny sammanfattning\",\"hypotheses\":[{\"id\":\"misfire.vacuum-leak\",\"reasoning\":\"Nytt resonemang\",\"nextChecks\":[\"Kontrollera slangar\"]}]}";
        var result = JsonSerializer.Deserialize<LlmResponse>(json, JsonOptions);

        Assert.NotNull(result);
        Assert.Equal("Ny sammanfattning", result!.Summary);
        Assert.Single(result.Hypotheses!);
        Assert.Equal("misfire.vacuum-leak", result.Hypotheses![0].Id);
        Assert.Equal("Nytt resonemang", result.Hypotheses![0].Reasoning);
        Assert.Single(result.Hypotheses![0].NextChecks!);
    }
}
