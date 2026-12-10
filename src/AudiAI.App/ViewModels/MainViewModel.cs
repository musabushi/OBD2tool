using System.Collections.ObjectModel;
using AudiAI.Core.Models;
using AudiAI.App.Services;
using AudiAI.Vehicle;
using AudiAI.Vehicle.Vag;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly DashboardViewModel _dashboard;
    private readonly InterfacesViewModel _interfaces;
    private readonly VehicleProfileRegistry _vehicleProfileRegistry;
    private readonly ObdIIViewModel _obdII;
    private readonly VagCatalogViewModel _vag;

    public MainViewModel(
        VehicleProfileRegistry vehicleProfileRegistry,
        DashboardViewModel dashboard,
        InterfacesViewModel interfaces,
        VehicleViewModel vehicle,
        DiagnosticsViewModel diagnostics,
        AiMechanicViewModel aiMechanic,
        HistoryViewModel history,
        SettingsViewModel settings,
        ObdIIViewModel obdII,
        VagCatalogViewModel vag)
    {
        _vehicleProfileRegistry = vehicleProfileRegistry;
        _dashboard = dashboard;
        _interfaces = interfaces;
        _obdII = obdII;
        _vag = vag;

        Pages =
        [
            new NavigationEntry("dashboard", "Översikt", "◈", dashboard),
            new NavigationEntry("vehicle", "Fordon", "▤", vehicle),
            new NavigationEntry("interfaces", "Gränssnitt", "⊙", interfaces),
            new NavigationEntry("diagnostics", "Diagnostik", "⌁", diagnostics),
            new NavigationEntry("ai", "AI-mekaniker", "✦", aiMechanic),
            new NavigationEntry("history", "Historik", "◷", history),
            new NavigationEntry("settings", "Inställningar", "⚙", settings),
            new NavigationEntry("obdii", "OBD-II", "🔍", obdII),
            new NavigationEntry("vag", "VAG-katalog", "▦", vag)
        ];

        SelectedPage = Pages[0];
        _interfaces.Interfaces.CollectionChanged += (_, _) => UpdateSummaries();
        UpdateSummaries();
    }

    public ObservableCollection<NavigationEntry> Pages { get; }

    [ObservableProperty]
    private NavigationEntry? selectedPage;

    [ObservableProperty]
    private string vehicleSummary = string.Empty;

    [ObservableProperty]
    private string connectionSummary = "Söker gränssnitt…";

    public string PhaseLabel => "Fas 1 · skrivskyddad";

    public async Task InitializeAsync()
    {
        await _interfaces.RefreshAsync();
    }

    partial void OnSelectedPageChanged(NavigationEntry? value)
    {
        if (value?.Key == "obdii")
        {
            // Ansluter bara till en redan öppnad session; startar aldrig en anslutning själv.
            _ = _obdII.RefreshStateAsync();
        }
    }

    private void UpdateSummaries()
    {
        var profile = _vehicleProfileRegistry.SelectedProfile;
        VehicleSummary = $"{profile.Manufacturer} {profile.Model} · {profile.ModelYear} · {profile.EngineCode}";

        var total = _interfaces.Interfaces.Count;
        var ready = _interfaces.Interfaces.Count(row => row.Availability is InterfaceAvailability.DriverReady
            or InterfaceAvailability.DevicePresent
            or InterfaceAvailability.Connected);

        ConnectionSummary = total == 0
            ? "Inga gränssnitt hittade"
            : $"{ready} av {total} gränssnitt redo";

        _dashboard.Apply(_interfaces.Interfaces);
    }
}
