using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>
/// View model for the ECU Identification page.
/// Reads UDS 0x22 DIDs F190-F199.
/// </summary>
public sealed partial class EcuIdentificationViewModel : ObservableObject
{
    private readonly EcuIdentificationService _ecuIdService;
    private readonly UdsService _udsService;

    public EcuIdentificationViewModel(
        EcuIdentificationService ecuIdService,
        UdsService udsService)
    {
        _ecuIdService = ecuIdService ?? throw new ArgumentNullException(nameof(ecuIdService));
        _udsService = udsService ?? throw new ArgumentNullException(nameof(udsService));

        Fields = new ObservableCollection<EcuIdFieldViewModel>();
    }

    /// <summary>ECU identification fields shown in the grid.</summary>
    public ObservableCollection<EcuIdFieldViewModel> Fields { get; }

    [ObservableProperty]
    private bool _isReading;

    [ObservableProperty]
    private string _statusText = "Redo för ECU-identifiering";

    /// <summary>True when a UDS session is open.</summary>
    public bool CanRead => _udsService.IsOpen && !IsReading;

    /// <summary>Call when the page is shown to refresh the CanRead state.</summary>
    public async Task RefreshStateAsync()
    {
        OnPropertyChanged(nameof(CanRead));
    }

    /// <summary>Reads ECU identification DIDs F190-F199.</summary>
    [RelayCommand(CanExecute = nameof(CanRead))]
    private async Task ReadEcuIdentificationAsync()
    {
        IsReading = true;
        StatusText = "Läser ECU-identifiering...";
        Fields.Clear();

        try
        {
            var result = await _ecuIdService.ReadEcuIdentificationAsync().ConfigureAwait(false);

            Fields.Add(new EcuIdFieldViewModel("VIN", result.Vin));
            Fields.Add(new EcuIdFieldViewModel("Tillverkare", result.Manufacturer));
            Fields.Add(new EcuIdFieldViewModel("ECU SW-version", result.EcuSwVersion));
            Fields.Add(new EcuIdFieldViewModel("Systemnamn", result.SystemName));
            Fields.Add(new EcuIdFieldViewModel("Systemleverantör", result.SystemSupplier));
            Fields.Add(new EcuIdFieldViewModel("ECU HW-version", result.EcuHwVersion));
            Fields.Add(new EcuIdFieldViewModel("ECU SW-version (detaljerad)", result.EcuSwVersionDetailed));
            Fields.Add(new EcuIdFieldViewModel("ECU serienummer", result.EcuSerial));
            Fields.Add(new EcuIdFieldViewModel("ECU SW-datum", result.EcuSwDate));
            Fields.Add(new EcuIdFieldViewModel("ECU HW-datum", result.EcuHwDate));

            StatusText = "ECU-identifiering läst";
        }
        catch (Exception ex)
        {
            StatusText = $"Fel: {ex.Message}";
        }
        finally
        {
            IsReading = false;
        }
    }
}

/// <summary>One row in the ECU Identification table.</summary>
public sealed partial class EcuIdFieldViewModel : ObservableObject
{
    public EcuIdFieldViewModel(string name, string value)
    {
        Name = name;
        Value = string.IsNullOrEmpty(value) ? "–" : value;
    }

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private string _value;
}