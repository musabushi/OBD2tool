using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using AudiAI.AI;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests;

public sealed class OpenAiCompatibleAiMechanicTests
{
    private static AiMechanicRequest RequestWithP0300() => new()
    {
        Vehicle = AudiA3_8P_Bgu.Create(),
        Dtcs = [new DtcRecord { Code = "P0300" }]
    };

    private static string ResponseWith(string content) => JsonSerializer.Serialize(new
    {
        choices = new[] { new { message = new { content = content.Trim() } } }
    });

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly string _response;
        public string? LastBody { get; private set; }
        public string? LastAuthHeader { get; private set; }

        public StubHandler(string response) => _response = response;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            LastAuthHeader = request.Headers.Authorization?.Parameter;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_response, Encoding.UTF8, "application/json")
            };
        }
    }

    [Fact]
    public async Task Refine_MergesReasoning_FromKnownHypothesis()
    {
        var handler = new StubHandler(ResponseWith("""
            {"summary":"Ny sammanfattning","hypotheses":[{"id":"misfire.vacuum-leak","reasoning":"Nytt resonemang","nextChecks":["Kontrollera slangar"]}]}
            """));
        var client = new OpenAiCompatibleAiMechanic(
            new HttpClient(handler),
            new AiProviderSettings
            {
                Provider = AiProviderKind.OpenAiCompatible,
                Endpoint = "https://example.test/v1/chat/completions",
                Model = "test-model"
            },
            _ => "test-key");

        var baseline = new AiMechanicResult(true, "Baslinje", Hypotheses:
        [
            new AiHypothesis
            {
                Id = "misfire.vacuum-leak",
                Title = "Tjuvluft",
                Strength = AiHypothesisStrength.Strong,
                Reasoning = "Gammalt resonemang",
                RelatedCodes = ["P0300"]
            }
        ]);

        var result = await client.RefineAsync(RequestWithP0300(), baseline);

        Assert.NotNull(result);
        Assert.Equal("Ny sammanfattning", result!.Summary);
        var hypothesis = Assert.Single(result.Hypotheses!);
        Assert.Equal("Nytt resonemang", hypothesis.Reasoning);
        Assert.Equal(AiHypothesisStrength.Strong, hypothesis.Strength);
        Assert.Equal("AI-formulering", result.Provider);
        Assert.DoesNotContain("WAUZZZ", handler.LastBody!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refine_RejectsInventedDtc()
    {
        var handler = new StubHandler(ResponseWith("""
            {"summary":"Fel","hypotheses":[{"id":"misfire.vacuum-leak","reasoning":"Byt P1234","nextChecks":[]}]}
            """));
        var client = new OpenAiCompatibleAiMechanic(
            new HttpClient(handler),
            new AiProviderSettings
            {
                Provider = AiProviderKind.OpenAiCompatible,
                Endpoint = "https://example.test/v1/chat/completions",
                Model = "test-model"
            },
            _ => "test-key");

        var baseline = new AiMechanicResult(true, "Baslinje", Hypotheses:
        [
            new AiHypothesis
            {
                Id = "misfire.vacuum-leak",
                Title = "Tjuvluft",
                Strength = AiHypothesisStrength.Strong,
                Reasoning = "Gammalt",
                RelatedCodes = ["P0300"]
            }
        ]);

        Assert.Null(await client.RefineAsync(RequestWithP0300(), baseline));
    }

    [Fact]
    public async Task Refine_DoesNotSendVin()
    {
        var handler = new StubHandler(ResponseWith("""
            {"summary":"OK","hypotheses":[{"id":"misfire.vacuum-leak","reasoning":"Test","nextChecks":[]}]}
            """));
        var client = new OpenAiCompatibleAiMechanic(
            new HttpClient(handler),
            new AiProviderSettings
            {
                Provider = AiProviderKind.OpenAiCompatible,
                Endpoint = "https://example.test/v1/chat/completions",
                Model = "test-model"
            },
            _ => "test-key");

        var request = new AiMechanicRequest
        {
            Vehicle = AudiA3_8P_Bgu.Create(),
            Dtcs = [new DtcRecord { Code = "P0300" }]
        };

        var baseline = new AiMechanicResult(true, "Baslinje", Hypotheses:
        [
            new AiHypothesis
            {
                Id = "misfire.vacuum-leak",
                Title = "Tjuvluft",
                Strength = AiHypothesisStrength.Strong,
                Reasoning = "Gammalt",
                RelatedCodes = ["P0300"]
            }
        ]);

        await client.RefineAsync(request, baseline);

        Assert.DoesNotContain("WAUZZZ", handler.LastBody!, StringComparison.Ordinal);
    }
}
