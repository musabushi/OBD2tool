namespace AudiAI.AI.Rules;

/// <summary>
/// Swedish descriptions for OBD-II P-codes. An unknown code returns null so the caller can
/// create an honest generic entry instead of inventing a cause.
/// </summary>
internal static class DiagnosticKnowledgeBase
{
    public static string? Describe(string code) => code switch
    {
        "P0112" => "Insugsluftgivare – signal för låg",
        "P0113" => "Insugsluftgivare – signal för hög",
        "P0128" => "Kylvätsketemperatur under termostatens reglerområde",
        "P0171" => "Blandning för mager, bank 1",
        "P0174" => "Blandning för mager, bank 2",
        "P0300" => "Slumpmässig misständning",
        "P0301" => "Misständning cylinder 1",
        "P0302" => "Misständning cylinder 2",
        "P0303" => "Misständning cylinder 3",
        "P0304" => "Misständning cylinder 4",
        "P0420" => "Katalysatorns effektivitet under gränsvärde, bank 1",
        "P0430" => "Katalysatorns effektivitet under gränsvärde, bank 2",
        "P0440" => "EVAP-systemets funktion",
        "P0442" => "Litet läckage i EVAP-systemet",
        "P0455" => "Stort läckage i EVAP-systemet",
        "P0507" => "Tomgångsvarvtal högre än förväntat",
        _ => null
    };
}
