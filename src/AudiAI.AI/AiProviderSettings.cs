namespace AudiAI.AI;

public enum AiProviderKind
{
    None = 0,
    OpenRouter = 1,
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
}
