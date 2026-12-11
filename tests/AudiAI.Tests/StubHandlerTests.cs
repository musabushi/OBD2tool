using System.Net;
using System.Net.Http;
using System.Text;
using Xunit;

namespace AudiAI.Tests;

public sealed class StubHandlerTests
{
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

    [Fact]
    public async Task HttpClient_WithStubHandler_CallsHandler()
    {
        var handler = new StubHandler("{\"test\":\"ok\"}");
        var client = new HttpClient(handler);

        var content = new StringContent("{\"hello\":\"world\"}", Encoding.UTF8, "application/json");
        var response = await client.PostAsync("https://example.test", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(handler.LastBody);
        Assert.Contains("hello", handler.LastBody!);
    }
}
