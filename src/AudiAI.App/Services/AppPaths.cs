using System.IO;
using AudiAI.AI;

namespace AudiAI.App.Services;

/// <summary>
/// Well-known application paths. Everything the app writes lives under
/// %LOCALAPPDATA%\AudiAIDiagnostic; nothing is written next to the executable.
/// </summary>
public static class AppPaths
{
    public const string DefaultVcdsLabelsDirectory = @"C:\Ross-Tech\VCDS\Labels";

    public static string RootDirectory { get; } =
        Environment.GetEnvironmentVariable("DIAGCORE_DATA_DIRECTORY") is { Length: > 0 } directory
            ? Path.GetFullPath(directory)
            : Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AudiAIDiagnostic");

    public static string DatabasePath => Path.Combine(RootDirectory, "audi-ai-diagnostic.db");

    public static string LogDirectory => Path.Combine(RootDirectory, "logs");

    public static string SettingsPath => Path.Combine(RootDirectory, "settings.json");

    /// <summary>
    /// Platsen d�r den publicerade 32-bitars J2534-v�rden installeras. Appen letar h�r f�rst,
    /// s� att en publicerad v�rd fungerar oberoende av var bygget k�rdes ifr�n.
    /// </summary>
    public static string J2534HostDirectory => Path.Combine(RootDirectory, "j2534host");

    /// <summary>
    /// Upplöst VCDS label-katalog: den konfigurerade sökvägen om den finns, annars
    /// standardvägen. Ingen katalog skapas — den ägs av VCDS-installationen.
    /// </summary>
    public static string ResolveVcdsLabelsDirectory(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return !string.IsNullOrWhiteSpace(settings.VcdsLabelsPath)
            && Directory.Exists(settings.VcdsLabelsPath)
                ? settings.VcdsLabelsPath
                : DefaultVcdsLabelsDirectory;
    }

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(LogDirectory);
    }
}

/// <summary>Persisted user settings. Secrets are never stored here.</summary>
public sealed class AppSettings
{
    public AiProviderSettings Ai { get; set; } = new();

    public string? PreferredInterfaceId { get; set; }

    public bool UseLightTheme { get; set; }

    public string UiLanguage { get; set; } = "sv-SE";

    /// <summary>Override för VCDS label-katalog. Null = auto-upptäckt standardväg.</summary>
    public string? VcdsLabelsPath { get; set; }

    /// <summary>Sparade favorit-artikelnummer i VAG-katalogen.</summary>
    public List<string> VagCatalogFavorites { get; set; } = new();
}
