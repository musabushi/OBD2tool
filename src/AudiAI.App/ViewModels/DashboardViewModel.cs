using System.Collections.ObjectModel;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

public sealed partial class DashboardViewModel : ObservableObject
{
    public DashboardViewModel(VehicleProfile profile) => Profile = profile;

    public VehicleProfile Profile { get; }

    public ObservableCollection<InterfaceRowViewModel> Interfaces { get; } = [];

    [ObservableProperty]
    private string interfaceSummary = "Söker efter installerade gränssnitt…";

    public string VehicleTitle => $"{Profile.Manufacturer} {Profile.Model}";

    public string VehicleSubtitle => $"{Profile.ModelYear} · {Profile.Engine} · {Profile.EngineCode}";

    public string DrivetrainTitle => $"{Profile.FuelType} · {Profile.Transmission}";

    public string SafetyNotice =>
        "Skrivskyddat läge. Inga kommandon skickas till fordonet i denna version.";

    public string PhaseNotice =>
        "Fas 1: fordonprofil, gränssnittsdetektering och skrivskyddad instrumentpanel.";

    public IReadOnlyList<string> Implemented { get; } =
    [
        "Fordonprofil för Audi A3 8P 2007, 1.6 MPI BGU",
        "J2534-detektering i både 64- och 32-bitars registervy",
        "VAS 6154-detektering via USB/PnP",
        "SQLite-databas med migrering",
        "Loggning till fil under %LOCALAPPDATA%"
    ];

    public IReadOnlyList<string> Pending { get; } =
    [
        "Fas 3: J2534-kommunikation via 32-bitarsbron",
        "Fas 4: OBD-II-läsning av VIN, felkoder och livedata",
        "Fas 5: VAG-specifik diagnostik efter verifierad kompatibilitet",
        "Fas 7: AI-mekaniker med evidensbaserad orsaksrangordning",
        "Fas 8: historik och PDF-rapporter"
    ];

    public void Apply(IEnumerable<InterfaceRowViewModel> rows)
    {
        Interfaces.Clear();
        foreach (var row in rows)
        {
            Interfaces.Add(row);
        }

        var total = Interfaces.Count;
        var ready = Interfaces.Count(r => r.IsReady);

        InterfaceSummary = total == 0
            ? "Inga gränssnitt hittades."
            : $"{ready} av {total} gränssnitt är redo för inläsning";

        OnPropertyChanged(nameof(InterfaceSummary));
    }
}
