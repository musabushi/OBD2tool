using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Threading;
using AudiAI.App.Services;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using AudiAI.Vehicle.Vag;
using CommunityToolkit.Mvvm.ComponentModel;
using Serilog;

namespace AudiAI.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    // Inner height of the battery icon fill, in px. The gauge maps 10-14.4 V onto 0-100 %.
    private const double BatteryFillMaxHeight = 8.0;

    private readonly DashboardViewModel _dashboard;
    private readonly InterfacesViewModel _interfaces;
    private readonly VehicleProfileRegistry _vehicleProfileRegistry;
    private readonly ObdIIViewModel _obdII;
    private readonly LiveDataViewModel _liveData;
    private readonly DiagnosticsViewModel _diagnostics;
    private readonly VagCatalogViewModel _vag;
    private readonly IDiagnosticSessionManager? _sessions;
    private readonly AiMechanicViewModel _aiMechanic;
    private readonly DispatcherTimer _batteryTimer;
    private string _previousPageKey = string.Empty;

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
        LiveDataViewModel liveData,
        VagCatalogViewModel vag,
        IDiagnosticSessionManager? sessions = null)
    {
        _vehicleProfileRegistry = vehicleProfileRegistry;
        _dashboard = dashboard;
        _interfaces = interfaces;
        _obdII = obdII;
        _liveData = liveData;
        _diagnostics = diagnostics;
        _vag = vag;
        _sessions = sessions;
        _aiMechanic = aiMechanic;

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
            new NavigationEntry("livedata", "Livedata", "📈", liveData),
            new NavigationEntry("vag", "VAG-katalog", "▦", vag)
        ];

        SelectedPage = Pages[0];
        _interfaces.Interfaces.CollectionChanged += (_, _) => UpdateSummaries();
        UpdateSummaries();
        ApplyBattery(BatteryGauge.Compute(null));

        // The corner gauge polls READ_VBATT (read-only) every 5 s, but only while a session
        // is already open — it never opens one by itself.
        _batteryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _batteryTimer.Tick += async (_, _) => await RefreshBatteryAsync();
        _batteryTimer.Start();
    }

    public ObservableCollection<NavigationEntry> Pages { get; }

    [ObservableProperty]
    private NavigationEntry? selectedPage;

    [ObservableProperty]
    private string vehicleSummary = string.Empty;

    [ObservableProperty]
    private string connectionSummary = "Söker gränssnitt…";

    [ObservableProperty]
    private string batteryVoltageText = "–";

    [ObservableProperty]
    private double batteryFillHeight;

    [ObservableProperty]
    private BatteryGaugeState batteryState = BatteryGaugeState.NoSession;

    public string PhaseLabel => "Fas 7 · skrivskyddad";

    public async Task InitializeAsync()
    {
        await _interfaces.RefreshAsync();
        await RefreshBatteryAsync();
    }

    /// <summary>
    /// Refreshes the corner battery gauge. Reads READ_VBATT (read-only) only on an interface
    /// whose session the user already opened; with no open session the gauge shows "–".
    /// </summary>
    public async Task RefreshBatteryAsync()
    {
        int? millivolts = null;

        var connectedRow = _interfaces.Interfaces.FirstOrDefault(row => row.IsConnected);
        if (connectedRow is not null && _sessions is not null)
        {
            try
            {
                millivolts = await _sessions.TryReadBatteryMillivoltsAsync(connectedRow.Descriptor.Id);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Kunde inte läsa batterispänning för {InterfaceId}", connectedRow.Descriptor.Id);
            }
        }

        ApplyBattery(BatteryGauge.Compute(millivolts));
    }

    private void ApplyBattery(BatteryGaugeSnapshot snapshot)
    {
        BatteryVoltageText = snapshot.VoltageText;
        BatteryFillHeight = snapshot.FillFraction * BatteryFillMaxHeight;
        BatteryState = snapshot.State;
    }

    partial void OnSelectedPageChanged(NavigationEntry? value)
    {
        if (value?.Key == "obdii")
        {
            // Ansluter bara till en redan öppnad session; startar aldrig en anslutning själv.
            _ = _obdII.RefreshStateAsync();
        }

        if (value?.Key == "livedata")
        {
            // En gång när sidan visas; pollingen startas manuellt med knappen.
            _ = _liveData.RefreshStateAsync();
        }

        if (value?.Key == "diagnostics")
        {
            // Ansluter bara till en redan öppnad session; skickar ingen trafik själv.
            _ = _diagnostics.RefreshStateAsync();
        }

        if (value?.Key == "ai")
        {
            // Ansluter bara till en redan öppnad session; startar ingen analys själv.
            _ = _aiMechanic.RefreshStateAsync();
        }

        // Ingen bakgrundstrafik på andra sidor: stoppa pollningen när man lämnar Livedata.
        if (_previousPageKey == "livedata" && value?.Key != "livedata" && _liveData.IsPolling)
        {
            _liveData.StopPolling();
        }

        _previousPageKey = value?.Key ?? string.Empty;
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

        // A scan can change which row is connected; repaint the corner gauge right away.
        _ = RefreshBatteryAsync();
    }
}
