using AudiAI.AI;
using Xunit;

namespace AudiAI.Tests;

public sealed class AiProviderSettingsTests
{
    [Fact]
    public void FromEnvironment_ReadsProviderEndpointModelAndKeyName()
    {
        var settings = AiProviderSettings.FromEnvironment(name => name switch
        {
            "AUDI_AI_PROVIDER" => "openai",
            "AUDI_AI_ENDPOINT" => "https://example.test/v1/chat/completions",
            "AUDI_AI_MODEL" => "test-model",
            "AUDI_AI_API_KEY_ENV" => "MY_TEST_KEY",
            _ => null
        });

        Assert.Equal(AiProviderKind.OpenAiCompatible, settings.Provider);
        Assert.Equal("https://example.test/v1/chat/completions", settings.Endpoint);
        Assert.Equal("test-model", settings.Model);
        Assert.Equal("MY_TEST_KEY", settings.ApiKeyEnvironmentVariable);
        Assert.True(settings.IsConfigured);
    }

    [Fact]
    public void LocalProvider_HasLocalhostDefault_AndNoKeyRequirement()
    {
        var settings = AiProviderSettings.FromEnvironment(name => name switch
        {
            "AUDI_AI_PROVIDER" => "local",
            "AUDI_AI_MODEL" => "qwen2.5:7b",
            _ => null
        });

        Assert.Equal(AiProviderKind.Local, settings.Provider);
        Assert.Equal("http://localhost:11434/v1/chat/completions", settings.Endpoint);
        Assert.True(settings.IsConfigured);
    }
}
