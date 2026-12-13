using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

public sealed partial class DashboardViewModel : ObservableObject
{
    // Display range for the battery bar: 10.0 V empty, 14.4 V full (same as the corner gauge).
    private const double BatteryMinVolts = 10.0;
    private const double BatteryMaxVolts = 14.4;

    private readonly BatteryVoltageService? _batteryVoltage;
    private readonly DispatcherTimer _batteryTimer;

    public DashboardViewModel(VehicleProfile profile, BatteryVoltageService? batteryVoltage = null)
    {
        Profile = profile;
        _batteryVoltage = batteryVoltage;

        // Polls the ECU (Mode 01 PID 0x42, read-only) every 2 s. When no session is open the
        // service reports Disconnected without sending anything, and the card never keeps a
        // stale voltage on screen.
        _batteryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _batteryTimer.Tick += async (_, _) => await RefreshBatteryVoltageAsync();
        _batteryTimer.Start();

        ApplyBatteryVoltage(BatteryVoltageResult.Disconnected());
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VehicleTitle))]
    [NotifyPropertyChangedFor(nameof(VehicleSubtitle))]
    [NotifyPropertyChangedFor(nameof(DrivetrainTitle))]
    private VehicleProfile profile;

    [ObservableProperty]
    private int? scannedEcuCount;

    [ObservableProperty]
    private int? observedDtcCount;

    [ObservableProperty]
    private string? scannedVin;

    public ObservableCollection<InterfaceRowViewModel> Interfaces { get; } = [];

    [ObservableProperty]
    private string interfaceSummary = "Söker efter installerade gränssnitt…";

    [ObservableProperty]
    private string batteryVoltageText = "–";

    [ObservableProperty]
    private string batteryStatusText = "Frånkopplad";

    [ObservableProperty]
    private string batteryVoltageDetail = string.Empty;

    [ObservableProperty]
    private double batteryVoltagePercent;

    [ObservableProperty]
    private BatteryVoltageStatus batteryVoltageStatus = BatteryVoltageStatus.Disconnected;

    public string VehicleTitle => $"{Profile.Manufacturer} {Profile.Model}";

    public string VehicleSubtitle => $"{Profile.ModelYear} · {Profile.Engine} · {Profile.EngineCode}";

    public string DrivetrainTitle => $"{Profile.FuelType} · {Profile.Transmission}";

    public void ApplyScan(AutoScanResult? scan)
    {
        var findings = scan?.Results ?? [];
        var identified = findings.Where(row =>
            row.Status is AutoScanEcuStatus.Ok or AutoScanEcuStatus.Fault
            && IsVin(row.Vin)).ToArray();
        var count = identified.Select(row => row.CanId).Distinct().Count();
        var positiveDtcs = findings.Where(row => row.Status == AutoScanEcuStatus.Fault && row.DtcCount > 0)
            .GroupBy(row => row.CanId)
            .Sum(group => group.Max(row => row.DtcCount));
        var vins = identified.Select(row => row.Vin).Distinct(StringComparer.Ordinal).ToArray();

        var noIdentityConflict = vins.Length <= 1;
        ScannedEcuCount = noIdentityConflict && count > 0 ? count : null;
        // A zero in the existing scan model can also represent a failed DTC read.
        ObservedDtcCount = noIdentityConflict && positiveDtcs > 0 ? positiveDtcs : null;
        ScannedVin = vins.Length == 1 ? vins[0] : null;
    }

    private static bool IsVin(string? vin) => vin is { Length: 17 }
        && vin.All(character => character is >= '0' and <= '9'
            or >= 'A' and <= 'H' or >= 'J' and <= 'N' or 'P' or >= 'R' and <= 'Z');

    /// <summary>Reads the ECU battery voltage once and repaints the card. Safe to call any time.</summary>
    public async Task RefreshBatteryVoltageAsync()
    {
        if (_batteryVoltage is null)
        {
            ApplyBatteryVoltage(BatteryVoltageResult.Disconnected());
            return;
        }

        BatteryVoltageResult result;
        try
        {
            result = await _batteryVoltage.ReadAsync();
        }
        catch (Exception ex)
        {
            result = BatteryVoltageResult.Error(ex.Message);
        }

        ApplyBatteryVoltage(result);
    }

    private void ApplyBatteryVoltage(BatteryVoltageResult result)
    {
        BatteryVoltageStatus = result.Status;
        BatteryVoltageDetail = result.Message;

        switch (result.Status)
        {
            case BatteryVoltageStatus.Live when result.Volts is { } volts:
                BatteryVoltageText = volts.ToString("0.00", CultureInfo.GetCultureInfo("sv-SE")) + " V";
                BatteryStatusText = "Live";
                BatteryVoltagePercent = Math.Clamp(
                    (volts - BatteryMinVolts) / (BatteryMaxVolts - BatteryMinVolts) * 100.0, 0.0, 100.0);
                break;
            case BatteryVoltageStatus.Unsupported:
                // PID 0x42 not supported by this ECU: show N/A, never an old value.
                BatteryVoltageText = "N/A";
                BatteryStatusText = "Stöds ej";
                BatteryVoltagePercent = 0.0;
                break;
            case BatteryVoltageStatus.Disconnected:
                BatteryVoltageText = "–";
                BatteryStatusText = "Frånkopplad";
                BatteryVoltagePercent = 0.0;
                break;
            default:
                BatteryVoltageText = "–";
                BatteryStatusText = "Fel";
                BatteryVoltagePercent = 0.0;
                break;
        }
    }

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
