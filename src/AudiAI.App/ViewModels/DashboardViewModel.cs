using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Threading;
using AudiAI.App.Services;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>Evidence state for one step in the diagnostic pipeline shown on the dashboard.</summary>
public enum DashboardStepState
{
    /// <summary>The step has a directly observed result.</summary>
    Verified,

    /// <summary>The step is possible but has no result yet.</summary>
    Pending,

    /// <summary>The step cannot run until an earlier step succeeds.</summary>
    Blocked,

    /// <summary>The step has not been attempted in this program run.</summary>
    NotRun,
    Simulated
}

/// <summary>One localized, evidence-labelled step in the dashboard pipeline.</summary>
public sealed record DashboardStepViewModel(
    string Title,
    string Detail,
    string StateLabel,
    DashboardStepState State);

public sealed partial class DashboardViewModel : ObservableObject
{
    // Display range for the battery bar: 10.0 V empty, 14.4 V full (same as the corner gauge).
    private const double BatteryMinVolts = 10.0;
    private const double BatteryMaxVolts = 14.4;

    private readonly VehicleProfileRegistry _registry;
    private readonly BatteryVoltageService? _batteryVoltage;
    private readonly bool _allowBatteryPolling;
    private readonly DispatcherTimer _batteryTimer;
    private readonly HashSet<InterfaceRowViewModel> _observedRows = [];
    private BatteryVoltageResult _lastBatteryResult = BatteryVoltageResult.Disconnected();
    private bool _simulatedScan;

    public DashboardViewModel(
        VehicleProfileRegistry registry,
        BatteryVoltageService? batteryVoltage = null,
        LocalizationService? localization = null,
        bool allowBatteryPolling = true)
    {
        _registry = registry;
        _batteryVoltage = batteryVoltage;
        _allowBatteryPolling = allowBatteryPolling;
        Text = localization ?? new LocalizationService();

        Text.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != "Item[]")
            {
                return;
            }

            foreach (var node in EcuTopologyNodes) node.RefreshLanguage();
            ApplyBatteryVoltage(_lastBatteryResult);
            RebuildSteps();
            OnPropertyChanged(nameof(InterfaceSummary));
            OnPropertyChanged(nameof(ProfileSourceText));
            OnPropertyChanged(nameof(EvidenceText));
            OnPropertyChanged(nameof(VehicleTitle));
            OnPropertyChanged(nameof(VehicleSubtitle));
            OnPropertyChanged(nameof(DrivetrainTitle));
            OnPropertyChanged(nameof(BatteryGaugeTitle));
            OnPropertyChanged(nameof(BatteryGaugeCaption));
            OnPropertyChanged(nameof(TelemetryEmptyText));
            OnPropertyChanged(nameof(AssistantEmptyText));
        };

        _registry.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VehicleProfileRegistry.SelectedProfile))
            {
                ApplyScan(null);
                OnPropertyChanged(nameof(Profile));
                OnPropertyChanged(nameof(HasProfile));
                OnPropertyChanged(nameof(VehicleTitle));
                OnPropertyChanged(nameof(VehicleSubtitle));
                OnPropertyChanged(nameof(DrivetrainTitle));
                OnPropertyChanged(nameof(ProfileSourceText));
                RebuildSteps();
            }
        };

        EcuTopologyNodes = EcuTopologyNodeViewModel.Build(Profile, null, Text);

        // Polls the ECU (Mode 01 PID 0x42, read-only) every 2 s. When no session is open the
        // service reports Disconnected without sending anything, and the card never keeps a
        // stale voltage on screen.
        _batteryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _batteryTimer.Tick += async (_, _) => await RefreshBatteryVoltageAsync();
        if (_allowBatteryPolling)
        {
            _batteryTimer.Start();
        }

        ApplyBatteryVoltage(BatteryVoltageResult.Disconnected());
        RebuildSteps();
    }

    /// <summary>Shared localization instance; the view binds language-sensitive strings through it.</summary>
    public LocalizationService Text { get; }

    public VehicleProfile? Profile => _registry.SelectedProfile;

    /// <summary>True when the user or a scan has selected a vehicle profile.</summary>
    public bool HasProfile => Profile is not null;

    [ObservableProperty]
    private int? scannedEcuCount;

    [ObservableProperty]
    private int? observedDtcCount;

    [ObservableProperty]
    private string? scannedVin;

    public ObservableCollection<InterfaceRowViewModel> Interfaces { get; } = [];

    /// <summary>Adapter → link → ECU response → fault codes, each with its own evidence state.</summary>
    public ObservableCollection<DashboardStepViewModel> Steps { get; } = [];

    [ObservableProperty]
    private string interfaceSummary = string.Empty;

    [ObservableProperty]
    private string batteryVoltageText = "–";

    [ObservableProperty]
    private string batteryStatusText = string.Empty;

    [ObservableProperty]
    private string batteryVoltageDetail = string.Empty;

    [ObservableProperty]
    private double batteryVoltagePercent;

    /// <summary>Needle rotation for the battery gauge, 0 % = -135°, 100 % = +135°.</summary>
    [ObservableProperty]
    private double batteryNeedleAngle = -135;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryIsFresh))]
    private BatteryVoltageStatus batteryVoltageStatus = BatteryVoltageStatus.Disconnected;

    /// <summary>True only while the ECU voltage is a fresh live reading.</summary>
    public bool BatteryIsFresh => BatteryVoltageStatus == BatteryVoltageStatus.Live;

    /// <summary>Dial title for the ECU voltage instrument.</summary>
    public string BatteryGaugeTitle => Text["Dashboard_EcuVoltage"];

    /// <summary>Read-only provenance line under the voltage dial.</summary>
    public string BatteryGaugeCaption => Text["Dashboard_BatterySource"];

    /// <summary>Shown while no live telemetry series exists; never a fabricated curve.</summary>
    public string TelemetryEmptyText => Text["Dashboard_TelemetryEmpty"];

    /// <summary>AI rail placeholder when no assessment exists yet.</summary>
    public string AssistantEmptyText => Text["Dashboard_AiEmpty"];

    /// <summary>Collapsible AI assistant rail (presentation state only).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AssistantChevron))]
    private bool isAssistantExpanded = true;

    public string AssistantChevron => IsAssistantExpanded ? "\uE70E" : "\uE70D";

    [RelayCommand]
    private void ToggleAssistant() => IsAssistantExpanded = !IsAssistantExpanded;

    public string VehicleTitle => Profile is not null
        ? $"{Profile.Manufacturer} {Profile.Model}"
        : Text["Dashboard_NoVehicleTitle"];

    public string VehicleSubtitle => Profile is not null
        ? $"{Profile.ModelYear} · {Profile.Engine} · {Profile.EngineCode}"
        : Text["Dashboard_NoVehicleMessage"];

    public string DrivetrainTitle => Profile is not null
        ? $"{Profile.FuelType} · {Profile.Transmission}"
        : Text["Dashboard_NoVehicleDrivetrain"];

    /// <summary>Where the displayed vehicle identity comes from. Never claims a vehicle read.</summary>
    public string ProfileSourceText => Profile is not null
        ? Text["Dashboard_ProfileSourceValue"]
        : Text["Dashboard_ProfileSourceNone"];

    /// <summary>What the dashboard numbers are based on.</summary>
    public string EvidenceText => Text["Dashboard_Evidence"];

    [ObservableProperty]
    private ObservableCollection<EcuTopologyNodeViewModel> ecuTopologyNodes = [];

    internal DiagnosticWorkspace? Workspace { private get; set; }

    internal void ResetWorkspace()
    {
        ApplyScan(null);
        ApplyBatteryVoltage(BatteryVoltageResult.Disconnected());
    }

    public void ApplyScan(AutoScanResult? scan)
    {
        if (scan is not null && Workspace is not null &&
            (!Workspace.HasSession || scan.Value.Source?.SessionId != Workspace.Session?.Id
             || scan.Value.Source?.InterfaceId != Workspace.InterfaceId))
        {
            scan = null;
        }
        if (Workspace?.IsSimulated == true && scan?.Source is { Route.IsSimulated: false } source)
        {
            scan = scan.Value with { Source = source with { Route = source.Route with { IsSimulated = true } } };
        }
        _simulatedScan = scan?.Source?.Route.IsSimulated == true;
        var findings = scan?.Results ?? [];
        var identified = findings.Where(row => IsVin(row.Vin)).ToArray();
        var count = findings.Where(row => IsVin(row.Vin) || row.Status is AutoScanEcuStatus.Ok or
                AutoScanEcuStatus.Fault or AutoScanEcuStatus.Responded)
            .Select(row => row.CanId).Distinct().Count();
        var verifiedDtcs = findings.Where(row => row.VerifiedDtcCount.HasValue)
            .GroupBy(row => row.CanId)
            .Select(group => group.Max(row => row.VerifiedDtcCount!.Value)).ToArray();
        var vins = identified.Select(row => row.Vin).Distinct(StringComparer.Ordinal).ToArray();

        var noIdentityConflict = vins.Length <= 1;
        EcuTopologyNodes = EcuTopologyNodeViewModel.Build(Profile, noIdentityConflict ? scan : null, Text);
        ScannedEcuCount = noIdentityConflict && count > 0 ? count : null;
        ObservedDtcCount = noIdentityConflict && verifiedDtcs.Length > 0 ? verifiedDtcs.Sum() : null;
        ScannedVin = vins.Length == 1 ? vins[0] : null;
        RebuildSteps();
    }

    private static bool IsVin(string? vin) => vin is { Length: 17 }
        && vin.All(character => character is >= '0' and <= '9'
            or >= 'A' and <= 'H' or >= 'J' and <= 'N' or 'P' or >= 'R' and <= 'Z');

    /// <summary>Reads the ECU battery voltage once and repaints the card. Safe to call any time.</summary>
    public async Task RefreshBatteryVoltageAsync()
    {
        var work = Workspace?.Capture() ?? default;
        if (!_allowBatteryPolling || _batteryVoltage is null || (Workspace is not null && work.Session is null))
        {
            ApplyBatteryVoltage(BatteryVoltageResult.Disconnected());
            return;
        }

        BatteryVoltageResult result;
        try
        {
            result = await _batteryVoltage.ReadAsync(cancellationToken: work.Token);
        }
        catch (Exception ex)
        {
            result = BatteryVoltageResult.Error(ex.Message);
        }

        if (work.IsCurrent) ApplyBatteryVoltage(result);
    }

    private void ApplyBatteryVoltage(BatteryVoltageResult result)
    {
        _lastBatteryResult = result;
        BatteryVoltageStatus = result.Status;
        BatteryVoltageDetail = result.Message;

        switch (result.Status)
        {
            case BatteryVoltageStatus.Live when result.Volts is { } volts:
                BatteryVoltageText = volts.ToString("0.00", Text.CurrentCulture) + " V";
                BatteryStatusText = Text[Workspace?.IsSimulated == true ? "Status_Simulated" : "Battery_Live"];
                BatteryVoltagePercent = Math.Clamp(
                    (volts - BatteryMinVolts) / (BatteryMaxVolts - BatteryMinVolts) * 100.0, 0.0, 100.0);
                break;
            case BatteryVoltageStatus.Unsupported:
                // PID 0x42 not supported by this ECU: show N/A, never an old value.
                BatteryVoltageText = "N/A";
                BatteryStatusText = Text["Status_Unsupported"];
                BatteryVoltagePercent = 0.0;
                break;
            case BatteryVoltageStatus.Disconnected:
                BatteryVoltageText = "–";
                BatteryStatusText = Text[Workspace?.HasSession == true ? "Status_Unavailable" : "Status_Disconnected"];
                BatteryVoltagePercent = 0.0;
                break;
            default:
                BatteryVoltageText = "–";
                BatteryStatusText = Text["Status_Error"];
                BatteryVoltagePercent = 0.0;
                break;
        }

        BatteryNeedleAngle = -135 + BatteryVoltagePercent * 2.7;
    }

    public void Apply(IEnumerable<InterfaceRowViewModel> rows)
    {
        var next = rows.ToList();

        foreach (var row in _observedRows)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        _observedRows.Clear();
        Interfaces.Clear();
        foreach (var row in next)
        {
            Interfaces.Add(row);
            if (_observedRows.Add(row))
            {
                row.PropertyChanged += OnRowChanged;
            }
        }

        OnPropertyChanged(nameof(InterfaceSummary));
        RebuildSteps();
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(InterfaceRowViewModel.IsConnected)
            or nameof(InterfaceRowViewModel.IsConnecting)
            or nameof(InterfaceRowViewModel.HasError))
        {
            RebuildSteps();
        }
    }

    /// <summary>Rebuilds the pipeline from observed state only. Missing reads stay "not run".</summary>
    private void RebuildSteps()
    {
        Steps.Clear();

        var total = Interfaces.Count;
        var ready = Interfaces.Count(row => row.IsReady);
        var open = Interfaces.Count(row => row.IsConnected);
        var connecting = Interfaces.Any(row => row.IsConnecting);

        InterfaceSummary = total == 0
            ? Text["Dashboard_NoInterfaces"]
            : Text.GetString("Dashboard_InterfacesReady", ready, total);

        var simulatedLink = Workspace?.IsSimulated == true;
        var adapterState = simulatedLink ? DashboardStepState.Simulated : total == 0
            ? DashboardStepState.NotRun
            : ready > 0 ? DashboardStepState.Pending : DashboardStepState.Blocked;
        var adapterDetail = total == 0
            ? Text["Dashboard_Step_None"]
            : Text.GetString("Dashboard_Step_Ready", ready, total);
        Steps.Add(new DashboardStepViewModel(
            Text["Dashboard_StepAdapter"], adapterDetail, StateLabel(adapterState), adapterState));

        var linkState = simulatedLink ? DashboardStepState.Simulated : open > 1
            ? DashboardStepState.Pending
            : open == 1 ? DashboardStepState.Verified
            : connecting ? DashboardStepState.Pending : DashboardStepState.Blocked;
        var linkDetail = open > 1
            ? Text["Dashboard_Step_Multiple"]
            : open == 1 ? Text["Dashboard_Step_LinkOpen"] : Text["Dashboard_Step_NoLink"];
        Steps.Add(new DashboardStepViewModel(
            Text["Dashboard_StepLink"], linkDetail, StateLabel(linkState), linkState));

        var evidence = _simulatedScan ? DashboardStepState.Simulated : DashboardStepState.Verified;
        var ecuState = ScannedEcuCount is > 0 ? evidence : DashboardStepState.NotRun;
        var ecuDetail = ScannedEcuCount is { } ecus
            ? Text.GetString("Dashboard_Step_EcuVerified", ecus)
            : Text["Dashboard_Step_EcuNone"];
        Steps.Add(new DashboardStepViewModel(
            Text["Dashboard_StepEcu"], ecuDetail, StateLabel(ecuState), ecuState));

        var dtcState = ObservedDtcCount is not null ? evidence : DashboardStepState.NotRun;
        var dtcDetail = ObservedDtcCount is { } dtcs
            ? Text.GetString("Dashboard_Step_DtcVerified", dtcs)
            : Text["Dashboard_Step_DtcNone"];
        Steps.Add(new DashboardStepViewModel(
            Text["Dashboard_StepFaults"], dtcDetail, StateLabel(dtcState), dtcState));
    }

    private string StateLabel(DashboardStepState state) => state switch
    {
        DashboardStepState.Verified => Text["Dashboard_StateVerified"],
        DashboardStepState.Simulated => Text["Status_Simulated"],
        DashboardStepState.Pending => Text["Dashboard_StatePending"],
        DashboardStepState.Blocked => Text["Dashboard_StateBlocked"],
        _ => Text["Dashboard_StateNotRun"]
    };
}
