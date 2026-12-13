using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using AudiAI.App.Services;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>Workflow page: identify vehicle via open session, or select manually from catalog.</summary>
public sealed partial class VehicleSelectionViewModel : ObservableObject
{
    private readonly VehicleProfileRegistry _registry;
    private readonly DiagnosticWorkspace? _workspace;
    private readonly VehicleVinReader? _reader;
    private DiagnosticWork _identifiedWork;
    private VehicleIdentityObservation? _observation;
    private readonly LocalizationService _text;

    public VehicleSelectionViewModel(
        VehicleProfileRegistry registry,
        IDiagnosticSessionManager? sessions = null,
        UdsService? uds = null,
        IOBDIIClient? obd = null,
        LocalizationService? localization = null,
        DiagnosticWorkspace? workspace = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _workspace = workspace ?? (sessions is null ? null : new DiagnosticWorkspace(registry, sessions));
        _reader = uds is null ? null : new VehicleVinReader(uds);
        _text = localization ?? new LocalizationService();

        CatalogProfiles = new ObservableCollection<VehicleProfile>(_registry.Profiles);
        FilteredCatalog = CollectionViewSource.GetDefaultView(CatalogProfiles);
        FilteredCatalog.GroupDescriptions.Add(new PropertyGroupDescription(nameof(VehicleProfile.Manufacturer)));
        FilteredCatalog.Filter = MatchesCatalog;
        if (_workspace is not null)
        {
            _workspace.Changed += (_, _) => ResetIdentification();
        }

        _text.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == "Item[]")
            {
                OnPropertyChanged(nameof(ObservationText));
                OnPropertyChanged(nameof(MatchText));
            }
        };

        _registry.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VehicleProfileRegistry.SelectedProfile))
            {
                OnPropertyChanged(nameof(CurrentProfile));
                OnPropertyChanged(nameof(HasCurrentProfile));
                ResetIdentification();
            }
        };
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSelectTabSelected))]
    private bool _isIdentifyTabSelected = true;

    public bool IsSelectTabSelected
    {
        get => !IsIdentifyTabSelected;
        set
        {
            if (value) IsIdentifyTabSelected = false;
        }
    }

    public LocalizationService Text => _text;

    public VehicleProfile? CurrentProfile => _registry.SelectedProfile;

    public bool HasCurrentProfile => CurrentProfile is not null;

    /// <summary>True when a session is open and identification can run.</summary>
    public bool CanIdentify => _reader is not null && _workspace?.HasSession == true;

    public bool RequiresSession => !CanIdentify;

    public string ObservationText => _observation is { } observation
        ? Text.GetString(observation.IsSimulated ? "VehicleSelection_SimulatedVin" : "VehicleSelection_SessionVin",
            observation.Method)
        : string.Empty;

    /// <summary>All catalog profiles.</summary>
    public ObservableCollection<VehicleProfile> CatalogProfiles { get; }

    /// <summary>Searchable/filterable projection of <see cref="CatalogProfiles"/>.</summary>
    public ICollectionView FilteredCatalog { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredCatalog))]
    private string _catalogSearchText = string.Empty;

    /// <summary>Current identification step.</summary>
    public enum IdentificationPhase { Idle, ReadingVin, MatchFound, NoMatch, Error }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowReading))]
    [NotifyPropertyChangedFor(nameof(ShowMatch))]
    [NotifyPropertyChangedFor(nameof(ShowNoMatch))]
    [NotifyPropertyChangedFor(nameof(ShowError))]
    private IdentificationPhase _currentPhase = IdentificationPhase.Idle;

    public bool ShowReading => CurrentPhase == IdentificationPhase.ReadingVin;
    public bool ShowMatch => CurrentPhase == IdentificationPhase.MatchFound;
    public bool ShowNoMatch => CurrentPhase == IdentificationPhase.NoMatch;
    public bool ShowError => CurrentPhase == IdentificationPhase.Error;

    [ObservableProperty]
    private string _vinText = string.Empty;

    [ObservableProperty]
    private string _errorText = string.Empty;

    public ObservableCollection<VehicleProfile> MatchedProfiles { get; } = [];
    public string MatchText => Text[MatchedProfiles.Count > 1 ? "VehicleSelection_AmbiguousMatch" : "VehicleSelection_CandidateMatch"];

    [RelayCommand(CanExecute = nameof(CanIdentify), IncludeCancelCommand = true)]
    private async Task IdentifyAsync(CancellationToken cancellationToken)
    {
        if (_workspace is null || _reader is null || !CanIdentify)
        {
            return;
        }

        ResetIdentification();
        var work = _workspace.Capture();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(work.Token, cancellationToken);
        CurrentPhase = IdentificationPhase.ReadingVin;

        try
        {
            var observation = await _reader.ReadAsync(work, linked.Token);
            if (!work.IsCurrent)
            {
                return;
            }

            linked.Token.ThrowIfCancellationRequested();
            if (observation is null)
            {
                ErrorText = Text["VehicleSelection_VinReadFailed"];
                CurrentPhase = IdentificationPhase.Error;
                return;
            }

            _identifiedWork = work;
            _observation = observation;
            VinText = observation.Vin;
            foreach (var profile in VehicleCatalogMatcher.FindCandidates(observation.Vin, CatalogProfiles))
            {
                MatchedProfiles.Add(profile);
            }

            OnPropertyChanged(nameof(ObservationText));
            OnPropertyChanged(nameof(MatchText));
            CurrentPhase = MatchedProfiles.Count == 0 ? IdentificationPhase.NoMatch : IdentificationPhase.MatchFound;
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            if (work.IsCurrent) ResetIdentification();
        }
        catch (Exception ex)
        {
            if (work.IsCurrent)
            {
                ErrorText = Text.GetString("VehicleSelection_Error", ex.Message);
                CurrentPhase = IdentificationPhase.Error;
            }
        }
    }

    [RelayCommand]
    private void ConfirmMatch(VehicleProfile? profile)
    {
        if (profile is not null && _observation is { } observation && _identifiedWork.IsCurrent &&
            MatchedProfiles.Any(candidate => ReferenceEquals(candidate, profile)) &&
            _registry.TrySelect(profile))
        {
            _workspace?.ConfirmIdentity(observation, profile);
        }
    }

    [RelayCommand]
    private void SelectProfile(VehicleProfile? profile)
    {
        if (profile is not null && CatalogProfiles.Any(candidate => ReferenceEquals(candidate, profile)))
        {
            _registry.TrySelect(profile);
        }
    }

    private void ResetIdentification()
    {
        CurrentPhase = IdentificationPhase.Idle;
        MatchedProfiles.Clear();
        _observation = null;
        VinText = string.Empty;
        ErrorText = string.Empty;
        OnPropertyChanged(nameof(ObservationText));
        OnPropertyChanged(nameof(MatchText));
        OnPropertyChanged(nameof(CanIdentify));
        OnPropertyChanged(nameof(RequiresSession));
        IdentifyCommand.NotifyCanExecuteChanged();
    }

    partial void OnCatalogSearchTextChanged(string value)
    {
        FilteredCatalog.Refresh();
    }

    private bool MatchesCatalog(object item)
    {
        if (item is not VehicleProfile profile || string.IsNullOrWhiteSpace(CatalogSearchText))
        {
            return item is VehicleProfile;
        }

        var term = CatalogSearchText.Trim().ToUpperInvariant();
        return profile.Manufacturer.Contains(term, StringComparison.OrdinalIgnoreCase)
            || profile.Model.Contains(term, StringComparison.OrdinalIgnoreCase)
            || profile.ModelYear.ToString(System.Globalization.CultureInfo.InvariantCulture).Contains(term, StringComparison.Ordinal)
            || (profile.Platform?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
            || profile.Engine.Contains(term, StringComparison.OrdinalIgnoreCase)
            || profile.EngineCode.Contains(term, StringComparison.OrdinalIgnoreCase)
            || (profile.Vin?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    public string GetBrandName(string manufacturer) => manufacturer switch
    {
        "Audi" => Text["VehicleSelection_BrandAudi"],
        "Volkswagen" => Text["VehicleSelection_BrandVolkswagen"],
        "Seat" => Text["VehicleSelection_BrandSeat"],
        "Škoda" => Text["VehicleSelection_BrandSkoda"],
        "Cupra" => Text["VehicleSelection_BrandCupra"],
        "Volkswagen Commercial Vehicles" => Text["VehicleSelection_BrandVWCommercial"],
        _ => manufacturer
    };
}
