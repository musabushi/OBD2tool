using System.Collections.ObjectModel;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly DashboardViewModel _dashboard;
    private readonly InterfacesViewModel _interfaces;
    private readonly VehicleProfile _profile;

    public MainViewModel(
        VehicleProfile profile,
        DashboardViewModel dashboard,
        InterfacesViewModel interfaces,
        VehicleViewModel vehicle,
        DiagnosticsViewModel diagnostics,
        AiMechanicViewModel aiMechanic,
        HistoryViewModel history,
        SettingsViewModel settings)
    {
        _profile = profile;
        _dashboard = dashboard;
        _interfaces = interfaces;

        Pages =
        [
            new NavigationEntry("dashboard", "Översikt", "◈", dashboard),
            new NavigationEntry("vehicle", "Fordon", "▤", vehicle),
            new NavigationEntry("interfaces", "Gränssnitt", "⊙", interfaces),
            new NavigationEntry("diagnostics", "Diagnostik", "⌁", diagnostics),
            new NavigationEntry("ai", "AI-mekaniker", "✦", aiMechanic),
            new NavigationEntry("history", "Historik", "◷", history),
            new NavigationEntry("settings", "Inställningar", "⚙", settings)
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

    private void UpdateSummaries()
    {
        VehicleSummary = $"{_profile.Manufacturer} {_profile.Model} · {_profile.ModelYear} · {_profile.EngineCode}";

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
