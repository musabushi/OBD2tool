using System.Collections.ObjectModel;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>
/// The Diagnostics page: read-only UDS (VIN via 0x22 0xF190 and DTCs via 0x19 0x02) over the
/// session the user already opened. It attaches to that session only, never opens a
/// connection, and refuses every write service locally.
/// </summary>
public sealed partial class DiagnosticsViewModel : ObservableObject
{
    private readonly UdsService _service;

    public DiagnosticsViewModel(UdsService service, IReadOnlyList<UdsEcuAddress>? ecus = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        Ecus = ecus ?? UdsCatalogue.Ecus;
        SelectedEcu = Ecus.FirstOrDefault();
    }

    /// <summary>Physical UDS addresses from the catalogue (all marked unverified).</summary>
    public IReadOnlyList<UdsEcuAddress> Ecus { get; }

    [ObservableProperty]
    private UdsEcuAddress? selectedEcu;

    /// <summary>True only when a session is already open; enables the read buttons.</summary>
    public bool CanRead => _service.IsOpen;

    [ObservableProperty]
    private string vinText = "–";

    [ObservableProperty]
    private string statusText = "Frånkopplad – anslut via Gränssnitt.";

    /// <summary>DTCs from the last successful 0x19 0x02 read; empty otherwise.</summary>
    public ObservableCollection<DtcRecord> Dtcs { get; } = [];

    /// <summary>Called when the page is shown: attaches to an open session, sends nothing.</summary>
    public async Task RefreshStateAsync()
    {
        await _service.AttachAsync();

        OnPropertyChanged(nameof(CanRead));

        if (CanRead)
        {
            StatusText = "Ansluten – läsning är skrivskyddad (UDS 0x22 / 0x19 0x02).";
        }
        else
        {
            VinText = "–";
            Dtcs.Clear();
            StatusText = "Frånkopplad – anslut via Gränssnitt.";
        }
    }

    [RelayCommand]
    public async Task ReadUdsVinAsync()
    {
        var canId = SelectedEcu?.CanId ?? UdsService.EngineCanId;
        var result = await _service.ReadVinUdsAsync(canId);

        VinText = result.Status switch
        {
            ReadingStatus.Live => result.Value ?? "–",
            ReadingStatus.Unsupported => "Stöds ej",
            ReadingStatus.Disconnected => "–",
            _ => "Fel"
        };

        StatusText = result.Status switch
        {
            ReadingStatus.Live => $"VIN läst från {SelectedEcu?.Name ?? "ECU"}.",
            ReadingStatus.Disconnected => "Frånkopplad – anslut via Gränssnitt.",
            _ => result.Message
        };
    }

    [RelayCommand]
    public async Task ReadUdsDtcsAsync()
    {
        var canId = SelectedEcu?.CanId ?? UdsService.EngineCanId;
        var result = await _service.ReadDtcsUdsAsync(mask: 0xFF, canId: canId);

        Dtcs.Clear();

        if (result.Status == ReadingStatus.Live)
        {
            foreach (var dtc in result.Value ?? [])
            {
                // Populate Swedish description from DTC catalogue
                var desc = DtcCatalogue.Lookup(dtc.Code);
                Dtcs.Add(dtc with { Description = desc });
            }

            StatusText = Dtcs.Count == 0
                ? "Inga felkoder rapporterade."
                : $"{Dtcs.Count} felkod(er) lästa från {SelectedEcu?.Name ?? "ECU"}.";
            return;
        }

        StatusText = result.Status == ReadingStatus.Disconnected
            ? "Frånkopplad – anslut via Gränssnitt."
            : result.Message;
    }
}
