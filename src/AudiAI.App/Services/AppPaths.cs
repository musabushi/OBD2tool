using System.IO;
using AudiAI.AI;

namespace AudiAI.App.Services;

/// <summary>
/// Well-known application paths. Everything the app writes lives under
/// %LOCALAPPDATA%\AudiAIDiagnostic; nothing is written next to the executable.
/// </summary>
public static class AppPaths
{
    public static string RootDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AudiAIDiagnostic");

    public static string DatabasePath => Path.Combine(RootDirectory, "audi-ai-diagnostic.db");

    public static string LogDirectory => Path.Combine(RootDirectory, "logs");

    public static string SettingsPath => Path.Combine(RootDirectory, "settings.json");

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
}
