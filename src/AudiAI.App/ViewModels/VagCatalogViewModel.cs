using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Data;
using AudiAI.App.Services;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using AudiAI.Vehicle.Vag;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>
/// VAG-katalog: slå upp mätblock från den lokala VCDS-installationen per
/// artikelnummer eller bläddra i label-filer per chassi. Rör ingen session
/// och gör ingen hårdvarukontakt.
/// </summary>
public sealed partial class VagCatalogViewModel : ObservableObject
{
    private readonly VagLabelLibrary _library;
    private readonly AppSettingsService _settings;
    private readonly VagCatalogExportService _exportService;
    private readonly VehicleProfileRegistry _registry;

    public VagCatalogViewModel(
        VehicleProfileRegistry registry,
        VagLabelLibrary library,
        AppSettingsService settings,
        VagCatalogExportService exportService,
        LocalizationService? localization = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _exportService = exportService ?? throw new ArgumentNullException(nameof(exportService));
        Text = localization ?? new LocalizationService();

        UpdateFromProfile();
        LoadFavorites();
        BuildEcuRows(null);
        FilteredEcus = CollectionViewSource.GetDefaultView(EcuRows);
        FilteredEcus.Filter = MatchesEcu;

        _registry.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VehicleProfileRegistry.SelectedProfile))
            {
                UpdateFromProfile();
            }
        };

        Text.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != "Item[]")
            {
                return;
            }

            OnPropertyChanged(nameof(LibraryStatus));
            OnPropertyChanged(nameof(EcuEvidenceText));
            OnPropertyChanged(nameof(ScanAtText));
            OnPropertyChanged(nameof(AnsweredCount));
            OnPropertyChanged(nameof(NoResponseCount));
            OnPropertyChanged(nameof(NotScannedCount));
            OnPropertyChanged(nameof(TotalEcuCount));
            foreach (var row in EcuRows)
            {
                row.RefreshText();
            }

            FilteredEcus.Refresh();
        };
    }

    private void UpdateFromProfile()
    {
        var profile = _registry.SelectedProfile;
        Chassis = profile is not null ? DeriveChassis(profile.Model) : string.Empty;
        EngineCode = profile?.EngineCode ?? string.Empty;
        OnPropertyChanged(nameof(CurrentProfile));
        OnPropertyChanged(nameof(HasProfile));
    }

    public VehicleProfile? CurrentProfile => _registry.SelectedProfile;

    public bool HasProfile => CurrentProfile is not null;

    /// <summary>Shared localization instance for this page.</summary>
    public LocalizationService Text { get; }

    /// <summary>ECU catalogue with the communication state from the latest Auto Scan.</summary>
    public ObservableCollection<EcuStatusRowViewModel> EcuRows { get; } = [];

    /// <summary>Searchable projection of <see cref="EcuRows"/>.</summary>
    public ICollectionView FilteredEcus { get; }

    private AutoScanResult? _scan;

    [ObservableProperty]
    private string _ecuSearchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScanRun))]
    [NotifyPropertyChangedFor(nameof(ScanAtText))]
    [NotifyPropertyChangedFor(nameof(AnsweredCount))]
    [NotifyPropertyChangedFor(nameof(NoResponseCount))]
    [NotifyPropertyChangedFor(nameof(NotScannedCount))]
    [NotifyPropertyChangedFor(nameof(TotalEcuCount))]
    private AutoScanResult? _lastScan;

    public bool HasScanRun => _scan is not null;

    public int TotalEcuCount => EcuRows.Count;

    public int AnsweredCount => EcuRows.Count(row => row.Status is AutoScanEcuStatus.Ok
        or AutoScanEcuStatus.Fault or AutoScanEcuStatus.Responded);

    public int NoResponseCount => EcuRows.Count(row => row.Status == AutoScanEcuStatus.NoResponse);

    public int NotScannedCount => EcuRows.Count(row => row.Status is null);

    /// <summary>Time of the latest scan; empty when nothing has been scanned.</summary>
    public string ScanAtText => _scan is { } scan
        ? Text.GetString("EcuStatus_ScanAt", scan.CompletedAt.ToLocalTime().ToString("g", Text.CurrentCulture))
        : string.Empty;

    public string EcuEvidenceText => Text["EcuStatus_Evidence"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEcuVisible))]
    private bool _isCatalogueVisible;

    /// <summary>True when the ECU communication list (default view) is shown.</summary>
    public bool IsEcuVisible => !IsCatalogueVisible;

    [RelayCommand]
    private void ShowEcus() => IsCatalogueVisible = false;

    [RelayCommand]
    private void ShowCatalogue() => IsCatalogueVisible = true;

    /// <summary>True when the ECU search/filter hides every row.</summary>
    public bool ShowNoEcuMatch => EcuRows.Count > 0 && !FilteredEcus.Cast<object>().Any();

    /// <summary>Applies the latest Auto Scan to the catalogue. Safe with null.</summary>
    public void ApplyScan(AutoScanResult? scan)
    {
        _scan = scan;
        LastScan = scan;
        BuildEcuRows(scan);
        FilteredEcus.Refresh();
        OnPropertyChanged(nameof(HasScanRun));
        OnPropertyChanged(nameof(ScanAtText));
        OnPropertyChanged(nameof(AnsweredCount));
        OnPropertyChanged(nameof(NoResponseCount));
        OnPropertyChanged(nameof(NotScannedCount));
        OnPropertyChanged(nameof(ShowNoEcuMatch));
    }

    partial void OnEcuSearchTextChanged(string value)
    {
        FilteredEcus.Refresh();
        OnPropertyChanged(nameof(ShowNoEcuMatch));
    }

    private bool MatchesEcu(object item)
    {
        if (item is not EcuStatusRowViewModel row || string.IsNullOrWhiteSpace(EcuSearchText))
        {
            return item is EcuStatusRowViewModel;
        }

        var term = EcuSearchText.Trim();
        return row.AddressText.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.Name.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    private void BuildEcuRows(AutoScanResult? scan)
    {
        var seen = new HashSet<long>();
        EcuRows.Clear();

        foreach (var address in UdsCatalogue.Ecus)
        {
            var match = FindResult(scan, address.CanId);
            EcuRows.Add(new EcuStatusRowViewModel(address, match, Text));
            seen.Add(address.CanId);
        }

        if (scan is null)
        {
            return;
        }

        // Extra responders that are not in the static catalogue are shown too, rather than
        // silently dropped. Their state still comes only from the observed scan row.
        foreach (var result in scan.Value.Results)
        {
            if (seen.Add(result.CanId))
            {
                EcuRows.Add(new EcuStatusRowViewModel(result, Text));
            }
        }
    }

    private static AutoScanEcuResult? FindResult(AutoScanResult? scan, int canId)
    {
        if (scan is not { } completed)
        {
            return null;
        }

        foreach (var result in completed.Results)
        {
            if (result.CanId == (uint)canId)
            {
                return result;
            }
        }

        return null;
    }

    /// <summary>True när VCDS label-katalogen kunde indexeras.</summary>
    public bool IsAvailable => _library.IsAvailable;

    /// <summary>Mänsklig statusrad: antal filer, krypterade .clb, eller varför den saknas.</summary>
    public string LibraryStatus
    {
        get
        {
            if (!IsAvailable)
            {
                return Text.GetString("ControlUnits_LibraryMissing", _library.Directory);
            }

            var encrypted = CountEncryptedClb();
            return Text.GetString("ControlUnits_LibrarySummary", _library.Count, encrypted);
        }
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchByPartNumberCommand))]
    private string _partNumber = string.Empty;

    [ObservableProperty]
    private string _engineCode = string.Empty;

    [ObservableProperty]
    private string _chassis = string.Empty;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private VagLabelEntry? _selectedLabel;

    public ObservableCollection<VagMeasuringBlockGroup> Groups { get; } = [];
    public ObservableCollection<VagLabelEntry> LabelFiles { get; } = [];
    public ObservableCollection<VagLabelRedirect> Redirects { get; } = [];

    [ObservableProperty]
    private bool _hasGroups;

    [ObservableProperty]
    private bool _hasRedirects;

    public ObservableCollection<string> Favorites { get; } = [];

    [RelayCommand]
    public void AddToFavorites()
    {
        if (string.IsNullOrWhiteSpace(PartNumber))
        {
            StatusText = Text["ControlUnits_NoPartNumber"];
            return;
        }

        var normalized = PartNumber.Trim().ToUpperInvariant().Replace(" ", "");
        if (!Favorites.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            Favorites.Add(normalized);
            SaveFavorites();
            StatusText = Text.GetString("ControlUnits_FavoriteSaved", normalized);
        }
        else
        {
            StatusText = Text.GetString("ControlUnits_FavoriteExists", normalized);
        }
    }

    [RelayCommand]
    public void RemoveFromFavorites(string partNumber)
    {
        var toRemove = Favorites.FirstOrDefault(f => f.Equals(partNumber, StringComparison.OrdinalIgnoreCase));
        if (toRemove is not null)
        {
            Favorites.Remove(toRemove);
            SaveFavorites();
            StatusText = Text.GetString("ControlUnits_FavoriteRemoved", toRemove);
        }
    }

    [RelayCommand]
    public void LoadFavorite(string partNumber)
    {
        PartNumber = partNumber;
        SearchByPartNumber();
    }

    private void LoadFavorites()
    {
        Favorites.Clear();
        foreach (var fav in _settings.Current.VagCatalogFavorites)
        {
            Favorites.Add(fav);
        }
    }

    private void SaveFavorites()
    {
        _settings.Current.VagCatalogFavorites = Favorites.ToList();
        _settings.Save();
    }

    /// <summary>Extraherar chassiprefixet från modellen, t.ex. "A3 8P" → "8P".</summary>
    public static string DeriveChassis(string? model)
    {
        var match = Regex.Match(model ?? string.Empty, @"\b[0-9][A-Z]\b");
        return match.Success ? match.Value : string.Empty;
    }

    private int CountEncryptedClb()
    {
        try
        {
            return Directory.Exists(_library.Directory)
                ? Directory.GetFiles(_library.Directory, "*.clb", SearchOption.TopDirectoryOnly).Length
                : 0;
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    partial void OnPartNumberChanged(string value) =>
        SetStatusAndCanExecute();

    partial void OnEngineCodeChanged(string value) =>
        SetStatusAndCanExecute();

    private void SetStatusAndCanExecute()
    {
        OnPropertyChanged(nameof(CanSearch));
        if (StatusText.Length > 0)
        {
            StatusText = string.Empty;
        }
    }

    private bool CanSearch =>
        IsAvailable && !string.IsNullOrWhiteSpace(PartNumber);

    partial void OnSelectedLabelChanged(VagLabelEntry? value)
    {
        if (value is not null)
        {
            ShowFile(value.File);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSearch))]
    public void SearchByPartNumber()
    {
        if (!CanSearch)
        {
            StatusText = Text["ControlUnits_NoSearchText"];
            return;
        }

        ClearResults();

        var resolved = _library.ResolveByPartNumber(PartNumber, EngineCode, Chassis);
        if (resolved is null)
        {
            StatusText = Text.GetString("ControlUnits_NoLabelMatch", PartNumber);
            return;
        }

        ShowFile(resolved);
    }

    [RelayCommand]
    public void BrowseChassis()
    {
        LabelFiles.Clear();
        SelectedLabel = null;
        ClearResults();

        foreach (var summary in _library.FindByChassis(Chassis))
        {
            LabelFiles.Add(new VagLabelEntry { File = _library.Load(summary) });
        }

        StatusText = LabelFiles.Count == 0
            ? Text.GetString("ControlUnits_NoChassisFiles", Chassis)
            : Text.GetString("ControlUnits_ChassisFileCount", LabelFiles.Count, Chassis);
    }

    [RelayCommand]
    public void ResolveSelected()
    {
        if (SelectedLabel is null)
        {
            StatusText = Text["ControlUnits_SelectLabelFirst"];
            return;
        }

        var resolved = _library.Resolve(SelectedLabel.File, PartNumber, EngineCode);
        if (resolved is null)
        {
            ClearResults();
            StatusText = Text["ControlUnits_ResolveFailed"];
            return;
        }

        ShowFile(resolved);
    }

    private void ShowFile(VagLabelFile file)
    {
        ClearResults();

        if (file.IsRedirectOnly)
        {
            foreach (var redirect in file.Redirects)
            {
                Redirects.Add(redirect);
            }

            HasRedirects = Redirects.Count > 0;
            StatusText = HasRedirects
                ? Text.GetString("ControlUnits_RedirectSummary", file.Id, Redirects.Count)
                : Text.GetString("ControlUnits_NoRedirects", file.Id);
        }
        else
        {
            foreach (var group in file.Groups)
            {
                Groups.Add(group);
            }

            HasGroups = Groups.Count > 0;
            StatusText = HasGroups
                ? Text.GetString("ControlUnits_GroupSummary", file.Id, Groups.Count)
                : Text.GetString("ControlUnits_NoGroups", file.Id);
        }
    }

    private void ClearResults()
    {
        Groups.Clear();
        Redirects.Clear();
        HasGroups = false;
        HasRedirects = false;
    }

    [RelayCommand]
    public void Export()
    {
        if (SelectedLabel is null)
        {
            StatusText = Text["ControlUnits_SelectLabelFirst"];
            return;
        }

        try
        {
            var path = _exportService.Export(SelectedLabel.File);
            StatusText = Text.GetString("ControlUnits_Exported", path);
        }
        catch (Exception ex)
        {
            StatusText = Text.GetString("ControlUnits_ExportFailed", ex.Message);
        }
    }
}

/// <summary>En visningsmodell för en indexerad label-fil.</summary>
public sealed record VagLabelEntry
{
    public required VagLabelFile File { get; init; }

    public string Id => File.Id;

    public string DisplayName => File.IsRedirectOnly
        ? $"{File.Id} · omdirigering ({File.Redirects.Count})"
        : $"{File.Id} · {File.Groups.Count} grupper";
}

/// <summary>
/// One control unit in the catalogue, decorated with the communication state observed in the
/// latest Auto Scan. Without a scan the row stays an unverified catalogue address.
/// </summary>
public sealed class EcuStatusRowViewModel : ObservableObject
{
    private readonly LocalizationService _text;
    private readonly AutoScanEcuResult? _result;

    public EcuStatusRowViewModel(UdsEcuAddress address, AutoScanEcuResult? result, LocalizationService text)
    {
        CanId = address.CanId;
        AddressText = $"0x{address.CanId:X3}";
        Name = address.Name;
        CatalogueNote = address.Note;
        _result = result;
        _text = text;
    }

    public EcuStatusRowViewModel(AutoScanEcuResult result, LocalizationService text)
    {
        CanId = (int)result.CanId;
        AddressText = $"0x{result.CanId:X3}";
        Name = result.Name;
        CatalogueNote = string.Empty;
        _result = result;
        _text = text;
    }

    public int CanId { get; }

    public string AddressText { get; }

    public string Name { get; }

    /// <summary>The catalogue's own note; never an observed fact.</summary>
    public string CatalogueNote { get; }

    /// <summary>Observed scan status, or null when this address has not been scanned.</summary>
    public AutoScanEcuStatus? Status => _result?.Status;

    public bool HasResult => _result is not null;

    public int? VerifiedDtcCount => _result?.VerifiedDtcCount;

    public string StateText => _result?.Status switch
    {
        AutoScanEcuStatus.Ok => _text["EcuStatus_Verified"],
        AutoScanEcuStatus.Fault => _text["EcuStatus_Fault"],
        AutoScanEcuStatus.NoResponse => _text["EcuStatus_NoResponse"],
        AutoScanEcuStatus.Responded => _text["EcuStatus_Verified"],
        AutoScanEcuStatus.Unsupported => _text["EcuStatus_Unsupported"],
        AutoScanEcuStatus.CommunicationError => _text["EcuStatus_CommError"],
        AutoScanEcuStatus.Skipped => _text["EcuStatus_Skipped"],
        _ => _text["EcuStatus_NotScanned"]
    };

    /// <summary>Where the state comes from: the latest scan or the static catalogue.</summary>
    public string EvidenceText => _result is null
        ? _text["EcuStatus_Catalogue"]
        : VerifiedDtcCount is { } count
            ? _text.GetString("EcuStatus_DtcRead", count)
            : _text["EcuStatus_DtcNotRead"];

    public string? NoteText => string.IsNullOrWhiteSpace(_result?.Note) ? null : _result.Value.Note;

    /// <summary>Re-raises localized members after a language switch.</summary>
    public void RefreshText()
    {
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(EvidenceText));
    }
}
