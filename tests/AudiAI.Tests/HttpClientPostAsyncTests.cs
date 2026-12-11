using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Xunit;

namespace AudiAI.Tests;

public sealed class HttpClientPostAsyncTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly string _response;
        public string? LastBody { get; private set; }
        public string? LastRequestUri { get; private set; }

        public StubHandler(string response) => _response = response;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri?.ToString();
            LastBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_response, Encoding.UTF8, "application/json")
            };
        }
    }

    [Fact]
    public async Task PostAsync_WithAnonymousObject_SerializesAndCallsHandler()
    {
        var handler = new StubHandler("{\"ok\":true}");
        var client = new HttpClient(handler);

        var body = new
        {
            model = "test-model",
            messages = new[]
            {
                new { role = "system", content = "test" },
                new { role = "user", content = "hello" }
            },
            temperature = 0.0,
            max_tokens = 1500
        };

        var jsonBody = JsonSerializer.Serialize(body);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/v1/chat/completions")
        {
            Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-key");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(handler.LastBody);
        Assert.Contains("test-model", handler.LastBody!);
        Assert.NotNull(handler.LastRequestUri);
    }
}
