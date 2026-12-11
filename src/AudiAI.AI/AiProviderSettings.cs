namespace AudiAI.AI;

public enum AiProviderKind
{
    None = 0,
    OpenAiCompatible = 1,
    Local = 2
}

/// <summary>
/// AI provider configuration. The API key is never stored here - only the name of the
/// environment variable that holds it, so no secret can end up in source control or the database.
/// </summary>
public sealed record AiProviderSettings
{
    public AiProviderKind Provider { get; init; } = AiProviderKind.None;

    public string Endpoint { get; init; } = string.Empty;

    public string Model { get; init; } = string.Empty;

    public string ApiKeyEnvironmentVariable { get; init; } = "AUDI_AI_OPENROUTER_KEY";

    public bool IsConfigured =>
        Provider != AiProviderKind.None
        && !string.IsNullOrWhiteSpace(Model)
        && !string.IsNullOrWhiteSpace(Endpoint);

    public static AiProviderSettings FromEnvironment(Func<string, string?>? read = null)
    {
        read ??= Environment.GetEnvironmentVariable;

        var providerStr = read("AUDI_AI_PROVIDER");
        var provider = providerStr switch
        {
            "openai" or "openrouter" or "compatible" => AiProviderKind.OpenAiCompatible,
            "local" => AiProviderKind.Local,
            _ => AiProviderKind.None
        };

        var endpoint = read("AUDI_AI_ENDPOINT") ?? string.Empty;
        var model = read("AUDI_AI_MODEL") ?? string.Empty;
        var apiKeyEnv = read("AUDI_AI_API_KEY_ENV") ?? "AUDI_AI_OPENROUTER_KEY";

        if (provider == AiProviderKind.Local && string.IsNullOrWhiteSpace(endpoint))
        {
            endpoint = "http://localhost:11434/v1/chat/completions";
        }

        return new AiProviderSettings
        {
            Provider = provider,
            Endpoint = endpoint,
            Model = model,
            ApiKeyEnvironmentVariable = apiKeyEnv
        };
    }
}
