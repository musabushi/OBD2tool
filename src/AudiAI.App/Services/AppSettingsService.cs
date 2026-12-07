using System.IO;
using System.Text.Json;
using Serilog;

namespace AudiAI.App.Services;

/// <summary>Loads and saves user settings as JSON. A malformed file never blocks startup.</summary>
public sealed class AppSettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    public AppSettings Current { get; private set; } = new();

    public void Load()
    {
        try
        {
            if (!File.Exists(AppPaths.SettingsPath))
            {
                return;
            }

            var json = File.ReadAllText(AppPaths.SettingsPath);
            Current = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Kunde inte läsa inställningsfilen, använder standardvärden");
            Current = new AppSettings();
        }
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(Current, SerializerOptions);
            File.WriteAllText(AppPaths.SettingsPath, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Kunde inte spara inställningsfilen");
        }
    }
}
