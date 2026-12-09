using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>
/// View model för OBD-II-mätningar. Läser endast (Mode 01) och skapar aldrig egna
/// värden: varje rad i <see cref="Measurements"/> kommer från ett verkligt svar.
/// </summary>
public sealed partial class ObdIIViewModel : ObservableObject
{
    private static readonly byte[] BitmapPids = [0x00, 0x20, 0x40, 0x60];

    private readonly IOBDIIClient _client;
    private readonly IReadOnlyList<SensorDefinition> _sensors;
    private readonly string? _outputDirectory;

    /// <summary>Sensorkatalogen som knapparna i vyn listar.</summary>
    public IReadOnlyList<SensorDefinition> Sensors => _sensors;

    /// <summary>Alla mätvärden som lästs sedan programmet startade.</summary>
    public ObservableCollection<SensorReading> Measurements { get; } = [];

    [ObservableProperty]
    private string _obdIIResponseText = "Ingen OBD-II-förfrågan skickad ännu.";

    public ObdIIViewModel(IOBDIIClient client, string? outputDirectory = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _sensors = ObdSensorCatalogue.Create();
        _outputDirectory = outputDirectory;
    }

    /// <summary>True när en diagnostiksession redan är öppen. Vyn använder detta för att låsa knappar.</summary>
    public bool CanSendObdII => _client.IsOpen;

    /// <summary>
    /// Ansluter till en redan öppnad session (öppnar aldrig en ny anslutning till bilen)
    /// och uppdaterar knappstatus. Anropas när OBD-II-sidan visas.
    /// </summary>
    public async Task RefreshStateAsync()
    {
        if (!_client.IsOpen)
        {
            try
            {
                await _client.OpenAsync();
            }
            catch (Exception ex)
            {
                ObdIIResponseText = $"Kunde inte läsa sessionsstatus: {ex.Message}";
            }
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

        if (!_client.IsOpen)
        {
            ObdIIResponseText = "Ingen öppen session. Anslut via Gränssnitt först.";
            return;
        }

        try
        {
            var result = await _client.SendRequestAsync(
                new ObdIIRequest(ObdIIMode.ShowCurrentData, (byte)sensor.ObdPid.Value),
                TimeSpan.FromSeconds(5));

            if (!result.Success || result.Response is null)
            {
                ObdIIResponseText = $"Misslyckades för {sensor.DisplayName}: {result.Message}";
                return;
            }

            var data = result.Response.Data.ToArray();
            if (data.Length == 0)
            {
                ObdIIResponseText = $"Tomt svar från ECU för {sensor.DisplayName}.";
                return;
            }

            var value = ObdIIProtocol.DecodePidValue(data, sensor.Scale, sensor.Offset);

            Measurements.Add(new SensorReading
            {
                Key = sensor.Key,
                Value = value,
                Unit = sensor.Unit,
                RecordedUtc = DateTimeOffset.UtcNow
            });

            ObdIIResponseText = $"Läst {sensor.DisplayName}: {value:F2} {sensor.Unit}";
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
        if (!_client.IsOpen)
        {
            ObdIIResponseText = "Ingen öppen session. Anslut via Gränssnitt först.";
            return;
        }

        var supportedPids = new HashSet<byte>();

        try
        {
            foreach (var bitmapPid in BitmapPids)
            {
                var result = await _client.SendRequestAsync(
                    new ObdIIRequest(ObdIIMode.ShowCurrentData, bitmapPid),
                    TimeSpan.FromSeconds(5));

                // ECU:er som inte stöder nästa block svarar negativt; behåll det vi redan hittat.
                if (!result.Success || result.Response is null)
                {
                    break;
                }

                var data = result.Response.Data.ToArray();
                if (data.Length < 4)
                {
                    break;
                }

                for (var i = 0; i < 4; i++)
                {
                    for (var bit = 0; bit < 8; bit++)
                    {
                        if ((data[i] & (0x80 >> bit)) == 0)
                        {
                            continue;
                        }

                        var pid = bitmapPid + (i * 8) + bit + 1;
                        if (pid is > 0 and <= 0xFF)
                        {
                            supportedPids.Add((byte)pid);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel vid läsning av stödda PIDs: {ex.Message}";
            return;
        }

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
