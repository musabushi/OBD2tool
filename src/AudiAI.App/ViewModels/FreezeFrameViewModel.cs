using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>
/// View model for the Freeze Frame page.
/// Reads Mode 02 PID data for a specific DTC.
/// </summary>
public sealed partial class FreezeFrameViewModel : ObservableObject
{
    private readonly FreezeFrameService _freezeFrameService;
    private readonly IOBDIIClient _client;

    public FreezeFrameViewModel(
        FreezeFrameService freezeFrameService,
        IOBDIIClient client)
    {
        _freezeFrameService = freezeFrameService ?? throw new ArgumentNullException(nameof(freezeFrameService));
        _client = client ?? throw new ArgumentNullException(nameof(client));

        Pids = new ObservableCollection<FreezeFramePidViewModel>();
    }

    /// <summary>Per-PID freeze frame data shown in the DataGrid.</summary>
    public ObservableCollection<FreezeFramePidViewModel> Pids { get; }

    [ObservableProperty]
    private bool _isReading;

    [ObservableProperty]
    private string _statusText = "Redo för Freeze Frame";

    /// <summary>True when an OBD-II session is open.</summary>
    public bool CanRead => _client.IsOpen && !IsReading;

    /// <summary>Call when the page is shown to refresh the CanRead state.</summary>
    public async Task RefreshStateAsync()
    {
        OnPropertyChanged(nameof(CanRead));
    }

    /// <summary>Reads freeze frame data for a specific DTC index.</summary>
    [RelayCommand(CanExecute = nameof(CanRead))]
    private async Task ReadFreezeFrameAsync(int dtcIndex)
    {
        IsReading = true;
        StatusText = "Läser Freeze Frame...";
        Pids.Clear();

        try
        {
            var result = await _freezeFrameService.ReadFreezeFrameAsync(dtcIndex).ConfigureAwait(false);

            if (result.Status == ReadingStatus.Live && result.Value != null)
            {
                foreach (var pid in result.Value.PidValues)
                {
                    Pids.Add(new FreezeFramePidViewModel(pid));
                }

                StatusText = result.Value.PidValues.Count > 0
                    ? $"Freeze Frame läst: {result.Value.PidValues.Count} PIDs"
                    : "Inga PIDs hittades i freeze frame";
            }
            else
            {
                StatusText = result.Message;
            }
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

/// <summary>One row in the Freeze Frame PID table.</summary>
public sealed partial class FreezeFramePidViewModel : ObservableObject
{
    public FreezeFramePidViewModel(FreezeFramePid pid)
    {
        PidHex = $"0x{pid.Pid:X2}";
        Name = pid.Name;
        Value = pid.Value;
        Unit = pid.Unit;
        Source = pid.Source;
    }

    [ObservableProperty]
    private string _pidHex;

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private double _value;

    [ObservableProperty]
    private string _unit;

    [ObservableProperty]
    private string _source;
}