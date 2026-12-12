using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using AudiAI.App.Services;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using AudiAI.Vehicle.Vag;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
    private readonly HistoryViewModel _history;
    private readonly SettingsViewModel _settings;
    private readonly ReportsViewModel _reports;
    private readonly ECUCodingViewModel _ecuCoding;
    private readonly AdaptationsViewModel _adaptations;
    private readonly AutoScanViewModel _autoScan;
    private readonly ReadinessViewModel _readiness;
    private readonly FreezeFrameViewModel _freezeFrame;
    private readonly EcuIdentificationViewModel _ecuIdentification;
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
        ReportsViewModel reports,
        ECUCodingViewModel ecuCoding,
        AdaptationsViewModel adaptations,
        AutoScanViewModel autoScan,
        ReadinessViewModel readiness,
        FreezeFrameViewModel freezeFrame,
        EcuIdentificationViewModel ecuIdentification,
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
        _history = history;
        _settings = settings;
        _reports = reports;
        _ecuCoding = ecuCoding;
        _adaptations = adaptations;
        _autoScan = autoScan;
        _readiness = readiness;
        _freezeFrame = freezeFrame;
        _ecuIdentification = ecuIdentification;

        // 15-page navigation matching the Professional OEM Dark UI spec
        Pages =
        [
            new NavigationEntry("dashboard", "Dashboard", "◈", dashboard),
            new NavigationEntry("vehicle", "Vehicle Overview", "▤", vehicle),
            new NavigationEntry("hardware", "Hardware Manager", "⊙", interfaces),
            new NavigationEntry("faultcodes", "Fault Codes", "⌁", diagnostics),
            new NavigationEntry("aimechanic", "AI Mechanic", "✦", aiMechanic),
            new NavigationEntry("reports", "Reports", "◷", reports),
            new NavigationEntry("settings", "Settings", "⚙", settings),
            new NavigationEntry("autoscan", "Auto Scan", "🔍", _autoScan),
            new NavigationEntry("readiness", "Readiness", "📋", _readiness),
            new NavigationEntry("freezeframe", "Freeze Frame", "❄", _freezeFrame),
            new NavigationEntry("ecuid", "ECU ID", "🆔", _ecuIdentification),
            new NavigationEntry("obdii", "OBD-II", "🔧", _obdII),
            new NavigationEntry("livedata", "Live Data", "📈", liveData),
            new NavigationEntry("controlunits", "Control Units", "▦", vag),
            new NavigationEntry("ecucoding", "ECU Coding", "⚙", ecuCoding),
            new NavigationEntry("adaptations", "Adaptations", "⚙", adaptations)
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

    [ObservableProperty]
    private bool isSidebarCollapsed = false;

    public string PhaseLabel => "Fas 7 · skrivskyddad";

    [RelayCommand]
    private void ToggleSidebar()
    {
        IsSidebarCollapsed = !IsSidebarCollapsed;
    }

    [RelayCommand]
    private void Navigate(NavigationEntry? entry)
    {
        if (entry is not null)
        {
            SelectedPage = entry;
        }
    }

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
        // Auto Scan (new dedicated page)
        if (value?.Key == "autoscan")
        {
            // Ansluter bara till en redan öppnad session; startar aldrig en anslutning själv.
            _ = _autoScan.RefreshStateAsync();
        }

        // Live Data
        if (value?.Key == "livedata")
        {
            // En gång när sidan visas; pollingen startas manuellt med knappen.
            _ = _liveData.RefreshStateAsync();
        }

        // Fault Codes (was Diagnostics)
        if (value?.Key == "faultcodes")
        {
            // Ansluter bara till en redan öppnad session; skickar ingen trafik själv.
            _ = _diagnostics.RefreshStateAsync();
        }

        // AI Mechanic
        if (value?.Key == "aimechanic")
        {
            // Ansluter bara till en redan öppnad session; startar ingen analys själv.
            _ = _aiMechanic.RefreshStateAsync();
        }

        // Hardware Manager (was Interfaces)
        if (value?.Key == "hardware")
        {
            _ = _interfaces.RefreshAsync();
        }

        // Control Units (was VAG-katalog)
        if (value?.Key == "controlunits")
        {
            // VAG-katalog initialiseras vid visning om det behövs
        }

        // Freeze Frame (Mode 02)
        if (value?.Key == "freezeframe")
        {
            _ = _freezeFrame.RefreshStateAsync();
        }

        // ECU Identification (UDS 0x22 F190-F199)
        if (value?.Key == "ecuid")
        {
            _ = _ecuIdentification.RefreshStateAsync();
        }

        // OBD-II (Mode 01/02/03/07/09)
        if (value?.Key == "obdii")
        {
            _ = _obdII.RefreshStateAsync();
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