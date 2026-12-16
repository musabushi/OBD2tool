using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>
/// View model för OBD-II-mätningar. Läser endast (Mode 01/02/03/07/09) via
/// <see cref="LiveDataService"/> (som serialiserar alla förfrågningar) och skapar aldrig egna
/// värden: varje rad i <see cref="Measurements"/> kommer från ett verkligt svar.
/// </summary>
public sealed partial class ObdIIViewModel : ObservableObject
{
    private readonly LiveDataService _service;
    private readonly IReadOnlyList<SensorDefinition> _sensors;
    private readonly string? _outputDirectory;

    /// <summary>
    /// PID:er som ECU:n annonserade vid senaste stödavsökningen i den här sessionen. Null betyder
    /// att avsökningen inte är gjord ännu; en enskild PID läses aldrig innan stödet är känt.
    /// </summary>
    private HashSet<byte>? _supportedPids;

    /// <summary>Sensorkatalogen som knapparna i vyn listar.</summary>
    public IReadOnlyList<SensorDefinition> Sensors => _sensors;

    /// <summary>Alla mätvärden som lästs sedan programmet startade.</summary>
    public ObservableCollection<SensorReading> Measurements { get; } = [];

    /// <summary>Felkoder från senaste Mode 03/07-läsningen.</summary>
    public ObservableCollection<DtcRecord> Dtcs { get; } = [];

    [ObservableProperty]
    private string _obdIIResponseText = "Ingen OBD-II-förfrågan skickad ännu.";

    public ObdIIViewModel(LiveDataService service, string? outputDirectory = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _sensors = ObdSensorCatalogue.Create();
        _outputDirectory = outputDirectory;
    }

    /// <summary>True när en diagnostiksession redan är öppen. Vyn använder detta för att låsa knappar.</summary>
    public bool CanSendObdII => _service.IsOpen;

    /// <summary>
    /// Ansluter till en redan öppnad session (öppnar aldrig en ny anslutning till bilen)
    /// och uppdaterar knappstatus. Anropas när OBD-II-sidan visas.
    /// </summary>
    public async Task RefreshStateAsync()
    {
        _supportedPids = null; // en ny/annan session kan annonsera ett annat PID-stöd
        try
        {
            await _service.AttachAsync();
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Kunde inte läsa sessionsstatus: {ex.Message}";
        }

        OnPropertyChanged(nameof(CanSendObdII));
    }

    [RelayCommand]
    public async Task ReadPidAsync(SensorDefinition? sensor)
    {
        if (sensor is null || sensor.ObdPid is null)
        {
            ObdIIResponseText = "Inget PID valt.";
            return;
        }

        if (!_service.IsOpen)
        {
            ObdIIResponseText = "Ingen öppen session. Anslut via Gränssnitt först.";
            return;
        }

        if (sensor.ObdPid is not (>= 0 and <= 0xFF))
        {
            ObdIIResponseText = $"{sensor.DisplayName}: ogiltigt PID i sensorkatalogen.";
            return;
        }

        var pid = (byte)sensor.ObdPid.Value;

        // ISO 15031-5: en PID får bara begäras när stödbitmappen har annonserat den.
        // Avsökningen görs en gång per session och återanvänds av efterföljande läsningar.
        try
        {
            if (_supportedPids is null)
            {
                var bitmap = await _service.ReadSupportedPidsAsync();
                if (bitmap.Status != ReadingStatus.Live || bitmap.Value is null)
                {
                    ObdIIResponseText = bitmap.Status == ReadingStatus.Unsupported
                        ? "ECU stöder inte PID-bitmap-läsning; PID-förfrågan skickades inte."
                        : $"Kunde inte verifiera PID-stöd: {bitmap.Message}. PID-förfrågan skickades inte.";
                    return;
                }

                _supportedPids = new HashSet<byte>(bitmap.Value);
            }
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel vid avsökning av PID-stöd: {ex.Message}. PID-förfrågan skickades inte.";
            return;
        }

        if (!_supportedPids.Contains(pid))
        {
            ObdIIResponseText =
                $"{sensor.DisplayName}: stöds ej av denna ECU (PID 0x{pid:X2} annonseras inte).";
            return;
        }

        try
        {
            var readings = await _service.ReadSensorsAsync([sensor], TimeSpan.FromSeconds(5));
            var reading = readings[0];

            switch (reading.Status)
            {
                case ReadingStatus.Live when reading.Value is { } value:
                    Measurements.Add(new SensorReading
                    {
                        Key = sensor.Key,
                        Value = value,
                        Unit = sensor.Unit,
                        RecordedUtc = DateTimeOffset.UtcNow
                    });
                    ObdIIResponseText = $"Läst {sensor.DisplayName}: {value:F2} {sensor.Unit}";
                    break;
                case ReadingStatus.Unsupported:
                    ObdIIResponseText = $"{sensor.DisplayName}: stöds ej av denna ECU (PID 0x{sensor.ObdPid.Value:X2}).";
                    break;
                case ReadingStatus.Disconnected:
                    ObdIIResponseText = "Ingen öppen session. Anslut via Gränssnitt först.";
                    break;
                default:
                    ObdIIResponseText = $"Misslyckades för {sensor.DisplayName}: {reading.Message}";
                    break;
            }
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel vid läsning av {sensor.DisplayName}: {ex.Message}";
        }
        finally
        {
            OnPropertyChanged(nameof(CanSendObdII));
        }
    }

    /// <summary>Läser stödda PID-bitmappar (0x00/0x20/0x40/0x60) och därefter varje stödd sensor i katalogen.</summary>
    [RelayCommand]
    public async Task ReadAllSupportedAsync()
    {
        if (!_service.IsOpen)
        {
            ObdIIResponseText = "Ingen öppen session. Anslut via Gränssnitt först.";
            return;
        }

        ReadResult<IReadOnlyList<byte>> bitmap;
        try
        {
            bitmap = await _service.ReadSupportedPidsAsync();
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel vid läsning av stödda PIDs: {ex.Message}";
            return;
        }

        if (bitmap.Status != ReadingStatus.Live || bitmap.Value is null)
        {
            ObdIIResponseText = bitmap.Status == ReadingStatus.Unsupported
                ? "ECU stöder inte PID-bitmap-läsning."
                : $"Kunde inte läsa stödda PIDs: {bitmap.Message}";
            return;
        }

        var supportedPids = new HashSet<byte>(bitmap.Value);
        _supportedPids = supportedPids;
        if (supportedPids.Count == 0)
        {
            ObdIIResponseText = "ECU rapporterade inga stödda PIDs.";
            return;
        }

        var read = 0;
        foreach (var sensor in _sensors.Where(s => s.ObdPid is not null && supportedPids.Contains((byte)s.ObdPid.Value)))
        {
            await ReadPidAsync(sensor);
            read++;
        }

        ObdIIResponseText = read == 0
            ? $"ECU stöder {supportedPids.Count} PIDs, men ingen finns i sensorkatalogen."
            : $"Läste {read} av {supportedPids.Count} stödda PIDs.";
    }

    /// <summary>Läser fordonets VIN (Mode 09, PID 0x02). Read-only.</summary>
    [RelayCommand]
    public async Task ReadVinAsync()
    {
        if (!_service.IsOpen)
        {
            ObdIIResponseText = "Ingen öppen session. Anslut via Gränssnitt först.";
            return;
        }

        try
        {
            var result = await _service.ReadVinAsync();
            ObdIIResponseText = result.Status == ReadingStatus.Live
                ? $"VIN: {result.Value}"
                : result.Status == ReadingStatus.Unsupported
                    ? "VIN stöds ej av denna ECU."
                    : $"Kunde inte läsa VIN: {result.Message}";
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel vid läsning av VIN: {ex.Message}";
        }
        finally
        {
            OnPropertyChanged(nameof(CanSendObdII));
        }
    }

    /// <summary>Läser bekräftade felkoder (Mode 03). Read-only – rensar aldrig något.</summary>
    [RelayCommand]
    public async Task ReadConfirmedDtcsAsync() =>
        await ReadDtcsAsync(isPending: false);

    /// <summary>Läser väntande felkoder (Mode 07). Read-only.</summary>
    [RelayCommand]
    public async Task ReadPendingDtcsAsync() =>
        await ReadDtcsAsync(isPending: true);

    private async Task ReadDtcsAsync(bool isPending)
    {
        if (!_service.IsOpen)
        {
            ObdIIResponseText = "Ingen öppen session. Anslut via Gränssnitt först.";
            return;
        }

        try
        {
            var result = isPending
                ? await _service.ReadPendingDtcsAsync()
                : await _service.ReadConfirmedDtcsAsync();

            if (result.Status == ReadingStatus.Live && result.Value is not null)
            {
                Dtcs.Clear();
                foreach (var dtc in result.Value)
                {
                    // Populate Swedish description from DTC catalogue
                    var desc = DtcCatalogue.Lookup(dtc.Code);
                    Dtcs.Add(dtc with { Description = desc });
                }

                ObdIIResponseText = isPending
                    ? $"Väntande DTC:er: {result.Value.Count} st"
                    : $"Bekräftade DTC:er: {result.Value.Count} st";
            }
            else
            {
                ObdIIResponseText = result.Status == ReadingStatus.Unsupported
                    ? "Felkodsläsning stöds ej av denna ECU."
                    : $"Kunde inte läsa felkoder: {result.Message}";
            }
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel vid läsning av felkoder: {ex.Message}";
        }
        finally
        {
            OnPropertyChanged(nameof(CanSendObdII));
        }
    }

    [RelayCommand]
    public async Task SaveMeasurementsAsync()
    {
        if (Measurements.Count == 0)
        {
            ObdIIResponseText = "Inga mätvärden att spara.";
            return;
        }

        try
        {
            var directory = _outputDirectory
                ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AudiAIDiagnostic");

            Directory.CreateDirectory(directory);

            var savedAt = DateTimeOffset.Now;
            var filePath = Path.Combine(
                directory,
                $"obdii-mätningar-{savedAt:yyyyMMdd}.json");

            var json = JsonSerializer.Serialize(Measurements, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            await File.WriteAllTextAsync(filePath, json);

            ObdIIResponseText = $"Sparade {Measurements.Count} mätningar till {filePath}";
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel vid sparning: {ex.Message}";
        }
    }
}
