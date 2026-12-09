namespace AudiAI.VwDpduProbe;

/// <summary>
/// Kommandoradsalternativ för den läs-endast D-PDU-proben. Ingen av alternativen
/// öppnar en anslutning till bilen; det enda som sker är att PDUAPI-dll:en
/// läggs in och (valfritt) moduler uppräknas.
/// </summary>
public sealed record ProbeOptions
{
    /// <summary>Standardväg till VW:s PDUAPI-dll.</summary>
    public const string DefaultDllPath = @"C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll";

    public required string DllPath { get; init; }
    public bool IncludeModules { get; init; }
    public bool ShowHelp { get; init; }

    public static bool TryParse(string[] args, out ProbeOptions options, out string? error)
    {
        var dllPath = DefaultDllPath;
        var includeModules = false;
        var showHelp = false;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--modules":
                    includeModules = true;
                    break;
                case "--help" or "-h":
                    showHelp = true;
                    break;
                case "--dll":
                    if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
                    {
                        options = default!;
                        error = "--dll kräver en sökväg.";
                        return false;
                    }

                    dllPath = args[++index];
                    break;
                default:
                    options = default!;
                    error = $"Okänt argument: {args[index]}";
                    return false;
            }
        }

        options = new ProbeOptions
        {
            DllPath = dllPath,
            IncludeModules = includeModules,
            ShowHelp = showHelp
        };
        error = null;
        return true;
    }
}
