namespace AudiAI.AI.Rules;

/// <summary>
/// Swedish descriptions for OBD-II P-codes. An unknown code returns null so the caller can
/// create an honest generic entry instead of inventing a cause.
/// </summary>
internal static class DiagnosticKnowledgeBase
{
    public static string? Describe(string code) => code switch
    {
        "P0300" => "Slumpmässig misständning",
        "P0301" => "Misständning cylinder 1",
        "P0302" => "Misständning cylinder 2",
        "P0303" => "Misständning cylinder 3",
        "P0304" => "Misständning cylinder 4",
        _ => null
    };
}
