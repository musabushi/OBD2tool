using System.Collections.ObjectModel;
using System.Windows.Input;
using AudiAI.AI;
using AudiAI.App.Services;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>ViewModel for the AI mechanic page. Captures a fresh snapshot and shows ranked hypotheses.</summary>
public sealed partial class AiMechanicViewModel : ObservableObject
{
    private readonly IDiagnosticSnapshotService _snapshot;
    private readonly IAiMechanicService _mechanic;
    private readonly VehicleProfileRegistry _registry;
    private readonly AiProviderSettings? _aiSettings;
    private readonly IReadOnlyList<SensorDefinition> _sensors;

    public AiMechanicViewModel(
        IDiagnosticSnapshotService snapshot,
        IAiMechanicService mechanic,
        VehicleProfileRegistry registry,
        AiProviderSettings? aiSettings = null,
        IReadOnlyList<SensorDefinition>? sensors = null)
    {
        _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        _mechanic = mechanic ?? throw new ArgumentNullException(nameof(mechanic));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _aiSettings = aiSettings;
        _sensors = sensors ?? ObdSensorCatalogue.Create().Where(s => s.ObdPid is not null).ToList();

        Dtcs = [];
        Hypotheses = [];
        Observations = [];
        StatusText = "Initialiserar…";
        CanAnalyze = false;
        UseAiPhrasing = false;

        _registry.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VehicleProfileRegistry.SelectedProfile))
            {
                OnPropertyChanged(nameof(CurrentVehicle));
                OnPropertyChanged(nameof(HasVehicle));
                // Reset analysis when vehicle changes
                Dtcs.Clear();
                Hypotheses.Clear();
                Observations.Clear();
                SummaryText = string.Empty;
                ProviderText = string.Empty;
            }
        };
    }

    public VehicleProfile? CurrentVehicle => _registry.SelectedProfile;

    public bool HasVehicle => CurrentVehicle is not null;

    public ObservableCollection<DtcRecord> Dtcs { get; }

    public ObservableCollection<AiHypothesis> Hypotheses { get; }

    public ObservableCollection<string> Observations { get; }

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private string _summaryText = string.Empty;

    [ObservableProperty]
    private string _providerText = string.Empty;

    [ObservableProperty]
    private bool _canAnalyze;

    [ObservableProperty]
    private bool _isAnalyzing;

    [ObservableProperty]
    private bool _useAiPhrasing;

    public bool AiAvailable => _aiSettings?.IsConfigured == true;

    internal DiagnosticWorkspace? Workspace { private get; set; }

    internal void ResetWorkspace()
    {
        CanAnalyze = Workspace?.HasSession == true && HasVehicle;
        StatusText = CanAnalyze ? "Redo – hämta data för analys." : "Välj fordon och öppna en session.";
        Dtcs.Clear();
        Hypotheses.Clear();
        Observations.Clear();
        SummaryText = string.Empty;
        ProviderText = string.Empty;
    }

    public async Task RefreshStateAsync()
    {
        var work = Workspace?.Capture() ?? default;
        try
        {
            await _snapshot.AttachAsync(work.Token);
            if (!work.IsCurrent) return;
            CanAnalyze = _snapshot.IsOpen && (Workspace is null || (work.Session is not null && HasVehicle));
            StatusText = CanAnalyze
                ? "Redo – hämta data för analys."
                : "Frånkopplad – anslut via Gränssnitt.";
            SummaryText = string.Empty;
            ProviderText = string.Empty;
            Dtcs.Clear();
            Hypotheses.Clear();
            Observations.Clear();
        }
        catch (Exception ex)
        {
            if (!work.IsCurrent) return;
            StatusText = $"Fel: {ex.Message}";
            CanAnalyze = false;
        }
    }

    [RelayCommand]
    public async Task AnalyzeAsync()
    {
        if (!CanAnalyze || IsAnalyzing || !HasVehicle)
        {
            return;
        }

        var work = Workspace?.Capture() ?? default;
        var vehicle = CurrentVehicle!;
        if (Workspace is not null && work.Session is null) return;

        IsAnalyzing = true;
        StatusText = "Analyserar…";

        try
        {
            var result = await _snapshot.CaptureAsync(
                vehicle,
                _sensors,
                TimeSpan.FromSeconds(2), work.Token);

            if (!work.IsCurrent || !ReferenceEquals(vehicle, CurrentVehicle)) return;

            if (result.Status != ReadingStatus.Live || result.Snapshot is null)
            {
                StatusText = result.Message;
                return;
            }

            Dtcs.Clear();
            foreach (var dtc in result.Snapshot.Dtcs)
            {
                Dtcs.Add(dtc);
            }

            var request = new AiMechanicRequest
            {
                Vehicle = result.Snapshot.Vehicle,
                Dtcs = result.Snapshot.Dtcs,
                LiveData = result.Snapshot.LiveData,
                UseAiPhrasing = UseAiPhrasing
            };

            var mechanicResult = await _mechanic.AnalyzeAsync(request, work.Token);
            if (!work.IsCurrent || !ReferenceEquals(vehicle, CurrentVehicle)) return;

            Hypotheses.Clear();
            if (mechanicResult.Hypotheses is not null)
            {
                foreach (var hypothesis in mechanicResult.Hypotheses)
                {
                    Hypotheses.Add(hypothesis);
                }
            }

            Observations.Clear();
            if (mechanicResult.Observations is not null)
            {
                foreach (var observation in mechanicResult.Observations)
                {
                    Observations.Add(observation);
                }
            }

            SummaryText = mechanicResult.Summary;
            ProviderText = mechanicResult.Provider;
            StatusText = $"Analys klar {DateTime.Now:HH:mm:ss} · {mechanicResult.Provider}";
        }
        catch (Exception ex)
        {
            if (work.IsCurrent && ReferenceEquals(vehicle, CurrentVehicle))
            {
                StatusText = $"Fel vid analys: {ex.Message}";
            }
        }
        finally
        {
            IsAnalyzing = false;
        }
    }
}
