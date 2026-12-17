using System.Collections.ObjectModel;
using System.Linq;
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
    private readonly AutoScanViewModel _autoScan;
    private readonly ReadinessViewModel _readiness;
    private readonly FreezeFrameViewModel _freezeFrame;
    private readonly EcuIdentificationViewModel _ecuIdentification;
    private readonly VehicleSelectionViewModel _vehicleSelection;
    private readonly DiagnosticWorkspace? _workspace;
    private readonly DispatcherTimer _batteryTimer;
    private bool _refreshingBattery;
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
        VehicleSelectionViewModel vehicleSelection,
        IDiagnosticSessionManager? sessions = null,
        AppSettingsService? uiSettings = null,
        LocalizationService? localization = null,
        DiagnosticWorkspace? workspace = null)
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
        _autoScan = autoScan;
        _readiness = readiness;
        _freezeFrame = freezeFrame;
        _ecuIdentification = ecuIdentification;
        _vehicleSelection = vehicleSelection;
        _workspace = workspace;
        if (_workspace is not null)
        {
            _dashboard.Workspace = _workspace;
            _autoScan.Workspace = _workspace;
            _diagnostics.Workspace = _workspace;
            _liveData.Workspace = _workspace;
            _aiMechanic.Workspace = _workspace;
            _workspace.Changed += (_, _) => InvalidateDiagnosticResults();
        }

        _uiSettings = uiSettings;
        Text = localization ?? new LocalizationService();
        Text.SetCulture(uiSettings?.Current.UiLanguage == "en-US" ? "en-US" : "sv-SE");
        IsLightTheme = uiSettings?.Current.UseLightTheme ?? false;
        IsEnglish = Text.CurrentCulture.Name == "en-US";

        var overview = new NavigationGroup("Group_Overview", Text);
        var diagnostic = new NavigationGroup("Group_Diagnostics", Text);
        var advanced = new NavigationGroup("Group_Advanced", Text);
        var intelligence = new NavigationGroup("Group_Intelligence", Text);
        var system = new NavigationGroup("Group_System", Text);
        Pages =
        [
            new("dashboard", "Nav_Dashboard", "\uE80F", dashboard, overview),
            new("vehicleselection", "Nav_VehicleSelection", "\uE804", vehicleSelection, overview),
            new("vehicle", "Nav_Vehicle", "\uE946", vehicle, overview),
            new("autoscan", "Nav_AutoScan", "\uE721", autoScan, diagnostic),
            new("hardware", "Nav_Hardware", "\uE88E", interfaces, diagnostic),
            new("controlunits", "Nav_ControlUnits", "\uE950", vag, diagnostic),
            new("faultcodes", "Nav_FaultCodes", "\uE7BA", diagnostics, diagnostic),
            new("livedata", "Nav_LiveData", "\uE9D2", liveData, diagnostic),
            new("freezeframe", "Nav_FreezeFrame", "\uE8B3", freezeFrame, diagnostic),
            new("readiness", "Nav_Readiness", "\uE9D5", readiness, diagnostic),
            new("ecuid", "Nav_EcuId", "\uE8A5", ecuIdentification, diagnostic),
            new("obdii", "Nav_ObdII", "\uE90F", obdII, diagnostic),
            new("measuring", "Nav_Measuring", "\uE9D2", null, advanced),
            new("ecucoding", "Nav_ECUCoding", "\uE943", ecuCoding, advanced, enabled: false),
            new("adaptations", "Nav_Adaptations", "\uE945", adaptations, advanced, enabled: false),
            new("basicsettings", "Nav_BasicSettings", "\uE9E9", null, advanced),
            new("outputtests", "Nav_OutputTests", "\uE768", null, advanced),
            new("servicefunctions", "Nav_ServiceFunctions", "\uE90F", null, advanced),
            new("aimechanic", "Nav_AIMechanic", "\uE99A", aiMechanic, intelligence),
            new("reports", "Nav_Reports", "\uE9F9", reports, intelligence),
            new("history", "Nav_History", "\uE81C", history, intelligence, enabled: false),
            new("protocol", "Nav_Protocol", "\uE756", null, system),
            new("settings", "Nav_Settings", "\uE713", settings, system)
        ];

        foreach (var page in Pages)
        {
            page.Group.Register(page);
        }

        // Planned, unavailable features start collapsed so the available diagnostics fit
        // without scrolling; every page stays in Pages and stays reachable by command.
        advanced.IsExpanded = false;

        SelectedPage = Pages[0];
        _interfaces.Interfaces.CollectionChanged += (_, _) => UpdateSummaries();
        _vehicleProfileRegistry.PropertyChanged += (_, _) => UpdateProfile();
        _interfaces.PropertyChanged += (_, _) => UpdateConnectionStatus();
        Text.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == "Item[]")
            {
                UpdateConnectionSummary();
            }
        };
        _autoScan.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(AutoScanViewModel.LastResult))
            {
                _dashboard.ApplyScan(_autoScan.LastResult);
                _vag.ApplyScan(_autoScan.LastResult);
            }
        };
        UpdateProfile();
        ConnectionSummary = Text["Shell_SearchingInterfaces"];
        UpdateSummaries();
        ApplyBattery(BatteryGauge.Compute(null));

        // The corner gauge polls READ_VBATT (read-only) every 5 s, but only while a session
        // is already open — it never opens one by itself.
        _batteryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _batteryTimer.Tick += async (_, _) => await RefreshBatteryAsync();
        if (!_interfaces.IsQualification)
        {
            _batteryTimer.Start();
        }
    }

    private void InvalidateDiagnosticResults()
    {
        _dashboard.ResetWorkspace();
        _vag.ApplyScan(null);
        _autoScan.ResetWorkspace();
        _diagnostics.ResetWorkspace();
        if (_workspace?.HasSession == true)
            _liveData.OnSessionStarted(_workspace.Session!.Id, _workspace.IsSimulated);
        else
            _liveData.ResetWorkspace();
        _aiMechanic.ResetWorkspace();
        ApplyBattery(BatteryGauge.Compute(null));
    }

    public ObservableCollection<NavigationEntry> Pages { get; }

    [ObservableProperty]
    private NavigationEntry? selectedPage;

    [ObservableProperty]
    private string vehicleSummary = string.Empty;

    [ObservableProperty]
    private string connectionSummary = string.Empty;

    [ObservableProperty]
    private string batteryVoltageText = "–";

    [ObservableProperty]
    private double batteryFillHeight;

    [ObservableProperty]
    private BatteryGaugeState batteryState = BatteryGaugeState.NoSession;

    [ObservableProperty]
    private bool isSidebarCollapsed = false;

    [RelayCommand]
    private void ToggleSidebar()
    {
        IsSidebarCollapsed = !IsSidebarCollapsed;
    }

    [RelayCommand]
    private void Navigate(NavigationEntry? entry)
    {
        if (entry?.IsAvailable == true)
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
        if (_interfaces.IsQualification || _refreshingBattery)
        {
            return;
        }

        var work = _workspace?.Capture() ?? default;
        int? millivolts = null;
        _refreshingBattery = true;
        try
        {
            if (_sessions is not null)
            {
                foreach (var row in _interfaces.Interfaces.Where(row => row.IsConnected).ToArray())
                {
                    if (!await _sessions.TryGetSessionIsOpen(row.Descriptor.Id))
                    {
                        _interfaces.MarkSessionClosed(row.Descriptor.Id);
                    }
                }

                var open = _interfaces.Interfaces.Where(row => row.IsConnected).Take(2).ToArray();
                if (open.Length == 1)
                {
                    var row = open[0];
                    millivolts = await _sessions.TryReadBatteryMillivoltsAsync(row.Descriptor.Id);
                    if (!row.IsConnected || !_interfaces.Interfaces.Contains(row)
                        || _interfaces.Interfaces.Count(candidate => candidate.IsConnected) != 1)
                    {
                        millivolts = null;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Kunde inte uppdatera anslutningsstatus och batterispänning");
        }
        finally
        {
            _refreshingBattery = false;
        }

        if (work.IsCurrent) ApplyBattery(BatteryGauge.Compute(millivolts));
    }

    private void ApplyBattery(BatteryGaugeSnapshot snapshot)
    {
        BatteryVoltageText = snapshot.VoltageText;
        BatteryFillHeight = snapshot.FillFraction * BatteryFillMaxHeight;
        BatteryState = snapshot.State;
        OnPropertyChanged(nameof(BatterySourceText));
    }

    partial void OnSelectedPageChanged(NavigationEntry? value)
    {
        if (_interfaces.IsQualification)
        {
            if (value?.Key == "hardware")
            {
                _ = _interfaces.RefreshAsync();
            }
            return;
        }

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
            _liveData.SetSessionState(HasOpenSession, _workspace?.IsSimulated == true);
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

        if (value?.Key == "readiness")
        {
            _ = _readiness.RefreshStateAsync();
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
        UpdateConnectionSummary();
        _dashboard.Apply(_interfaces.Interfaces);
        ObserveInterfaces();

        // A scan can change which row is connected; repaint the corner gauge right away.
        _ = RefreshBatteryAsync();
    }

    private void UpdateConnectionSummary()
    {
        var total = _interfaces.Interfaces.Count;
        var ready = _interfaces.Interfaces.Count(row => row.Availability is InterfaceAvailability.DriverReady
            or InterfaceAvailability.DevicePresent
            or InterfaceAvailability.Connected);

        ConnectionSummary = total == 0
            ? Text["Shell_NoInterfaces"]
            : Text.GetString("Shell_InterfacesReady", ready, total);
    }
}
