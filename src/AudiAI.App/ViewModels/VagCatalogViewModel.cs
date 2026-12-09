using System.Collections.ObjectModel;
using System.IO;
using System.Text.RegularExpressions;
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
    private readonly VehicleProfile _profile;
    private readonly VagLabelLibrary _library;
    private readonly object _resultsLock = new();

    public VagCatalogViewModel(VehicleProfile profile, VagLabelLibrary library)
    {
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _library = library ?? throw new ArgumentNullException(nameof(library));

        Chassis = DeriveChassis(profile.Model);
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
                return $"VCDS label-filer hittades inte: {_library.Directory}";
            }

            var encrypted = CountEncryptedClb();
            return $"{_library.Count} label-filer · {encrypted} krypterade .clb visas inte";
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
            StatusText = "Ange ett artikelnummer först.";
            return;
        }

        ClearResults();

        var resolved = _library.ResolveByPartNumber(PartNumber, EngineCode, Chassis);
        if (resolved is null)
        {
            StatusText = $"Ingen label-fil matchar \"{PartNumber}\".";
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
            ? $"Inga label-filer för chassi \"{Chassis}\"."
            : $"{LabelFiles.Count} filer för chassi {Chassis}.";
    }

    [RelayCommand]
    public void ResolveSelected()
    {
        if (SelectedLabel is null)
        {
            StatusText = "Välj en label-fil först.";
            return;
        }

        var resolved = _library.Resolve(SelectedLabel.File, PartNumber, EngineCode);
        if (resolved is null)
        {
            ClearResults();
            StatusText = "Kunde inte lösa upp omdirigeringen med angivet artikelnummer.";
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
                ? $"{file.Id} är en omdirigering ({Redirects.Count} mål). Ange artikelnummer och välj Lös upp."
                : $"{file.Id} har inga läsbara omdirigeringar.";
        }
        else
        {
            foreach (var group in file.Groups)
            {
                Groups.Add(group);
            }

            HasGroups = Groups.Count > 0;
            StatusText = HasGroups
                ? $"{file.Id} · {Groups.Count} grupper"
                : $"{file.Id} har inga mätblock.";
        }
    }

    private void ClearResults()
    {
        Groups.Clear();
        Redirects.Clear();
        HasGroups = false;
        HasRedirects = false;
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
