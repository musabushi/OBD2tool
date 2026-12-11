using System.Reflection;
using AudiAI.AI;
using AudiAI.App.Services;

namespace AudiAI.App.ViewModels;

public sealed class SettingsViewModel
{
    private readonly AppSettingsService _settings;

    public SettingsViewModel(AppSettingsService settings, AiProviderSettings? ai = null) => _settings = settings;

    public string DatabasePath => AppPaths.DatabasePath;

    public string LogDirectory => AppPaths.LogDirectory;

    public string VcdsLabelsPath => AppPaths.ResolveVcdsLabelsDirectory(_settings.Current);

    public string AiProviderText => _settings.Current.Ai.Provider switch
    {
        AiProviderKind.OpenAiCompatible => "OpenAI-kompatibel",
        AiProviderKind.Local => "Lokal LLM",
        _ => "Ingen vald"
    };

    public string AiModelText => string.IsNullOrWhiteSpace(_settings.Current.Ai.Model)
        ? "Inte konfigurerad"
        : _settings.Current.Ai.Model;

    public string AiKeyText => $"Nyckel läses från miljövariabeln {_settings.Current.Ai.ApiKeyEnvironmentVariable}";

    public string ReportText => "PDF-rapporter implementeras i fas 8.";

    public string SafetyText =>
        "Versionen är strikt skrivskyddad. ECU-flashning, immobilizer, säkerhetsåtkomst, "
        + "aktivering av ställdon och oregistrerade skrivningar är inte implementerade och kommer "
        + "inte att läggas till utan dokumenterat protokoll, kompatibilitetskontroll och uttryckligt "
        + "godkännande.";

    public string VersionText =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";

    public string VersionLabel => $"Version {VersionText} (fas 7)";
}
