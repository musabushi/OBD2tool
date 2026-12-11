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

    public VehicleProfile Profile { get; }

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

    public string SafetyNotice =>
        "Skrivskyddat läge. Inga kommandon skickas till fordonet i denna version.";

    public string PhaseNotice =>
        "Fas 7: AI-mekaniker med evidensbaserad analys (offline-regelbaserad, valfri AI-formulering). VIN skickas aldrig till extern leverantör.";

    public IReadOnlyList<string> Implemented { get; } =
    [
        "Fordonprofil för Audi A3 8P 2007, 1.6 MPI BGU",
        "J2534-detektering i både 64- och 32-bitars registervy",
        "VAS 6154-detektering via USB/PnP",
        "J2534-kommunikation via 32-bitarsbron (ISO-TP över CAN)",
        "OBD-II read-only: VIN, felkoder (Mode 03/07) och livedata (Mode 01)",
        "Livedata-sida: live-polling av sensorer var 2:a sekund",
        "Live-graf på Livedata-sidan (ringbuffert per sensor, max 120 punkter)",
        "UDS read-only (VIN 0xF190, DTC 0x19 0x02) via J2534",
        "Batterispänningsövervakning (PID 0x42 + READ_VBATT)",
        "SQLite-databas med migrering",
        "Loggning till fil under %LOCALAPPDATA%",
        "AI-mekaniker: offline regelbaserad analys (misfire, mager blandning, katalysator, termostat, EVAP, tomgång, generiska koder), ärlig hantering av okända koder och saknad livedata",
        "Valfri AI-formulering (OpenAI-kompatibel endpoint – moln eller lokal Ollama/LM Studio), opt-in per analys, VIN skickas aldrig"
    ];

    public IReadOnlyList<string> Pending { get; } =
    [
        "Verifiering mot riktig A3 8P (kabel i, tändning på) – även UDS-adresser och DIDs",
        "Fas 5b: VAG-specifik diagnostik (VW PDU API) efter verifierad kompatibilitet",
        "Fas 8: historik och PDF-rapporter"
    ];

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
