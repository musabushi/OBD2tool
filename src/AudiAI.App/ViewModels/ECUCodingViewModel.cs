using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>View model for ECU Coding - placeholder implementation for Phase 8+.</summary>
public sealed partial class ECUCodingViewModel : ObservableObject
{
    public ECUCodingViewModel()
    {
        AvailableFeatures =
        [
            new CodingFeature("Ljus", "Kodning av ljusfunktioner (dagljus, fjärrljus, osv.)", false),
            new CodingFeature("Dörrar", "Centrallåsning, komfortöppning, barnlås", false),
            new CodingFeature("Instrumentpanel", "Visning av bränsleförbrukning, temperaturer, osv.", false),
            new CodingFeature("Motor", "Start/stopp, tomgång, motorinställning", false),
            new CodingFeature("Komfort", "Fönsterhissar, speglar, säten", false),
        ];
    }

    public ObservableCollection<CodingFeature> AvailableFeatures { get; }

    [ObservableProperty]
    private CodingFeature? selectedFeature;

    [RelayCommand]
    private void SelectFeature(CodingFeature? feature)
    {
        if (feature is null)
        {
            return;
        }
        SelectedFeature = feature;
        // TODO: Navigate to feature-specific coding view
    }

    [RelayCommand]
    private async Task ReadCurrentCodingAsync()
    {
        // TODO: Implement reading current coding from ECU
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task WriteCodingAsync()
    {
        // Skrivning till ECU är avstängd: denna version är strikt skrivskyddad.
        await Task.CompletedTask;
    }
}

/// <summary>Represents an available coding feature category.</summary>
public sealed partial class CodingFeature : ObservableObject
{
    public CodingFeature(string name, string description, bool isAvailable)
    {
        Name = name;
        Description = description;
        IsAvailable = isAvailable;
    }

    public string Name { get; }
    public string Description { get; }
    public bool IsAvailable { get; }
}
