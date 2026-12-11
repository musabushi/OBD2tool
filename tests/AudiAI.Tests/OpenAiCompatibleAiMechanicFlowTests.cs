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

public sealed class OpenAiCompatibleAiMechanicFlowTests
{
    private static AiMechanicRequest RequestWithP0300() => new()
    {
        Vehicle = AudiA3_8P_Bgu.Create(),
        Dtcs = [new DtcRecord { Code = "P0300" }]
    };

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly string _response;
        public string? LastBody { get; private set; }

        public StubHandler(string response) => _response = response;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_response, Encoding.UTF8, "application/json")
            };
        }
    }

    private static string ResponseWith(string content) => JsonSerializer.Serialize(new
    {
        choices = new[] { new { message = new { content = content.Trim() } } }
    });

    [Fact]
    public async Task FullFlow_ParsesResponse()
    {
        var jsonContent = "{\"summary\":\"Ny sammanfattning\",\"hypotheses\":[{\"id\":\"misfire.vacuum-leak\",\"reasoning\":\"Nytt resonemang\",\"nextChecks\":[\"Kontrollera slangar\"]}]}";
        var handler = new StubHandler(ResponseWith(jsonContent));
        var httpClient = new HttpClient(handler);

        var settings = new AiProviderSettings
        {
            Provider = AiProviderKind.OpenAiCompatible,
            Endpoint = "https://example.test/v1/chat/completions",
            Model = "test-model"
        };

        var client = new OpenAiCompatibleAiMechanic(httpClient, settings, _ => "test-key");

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

        Assert.NotNull(handler.LastBody);
        Assert.Contains("misfire.vacuum-leak", handler.LastBody!);
        Assert.NotNull(result);
    }
}
