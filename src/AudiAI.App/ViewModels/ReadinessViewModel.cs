using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Core.ObdII;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>
/// View model for the Readiness/Emissions page.
/// Reads Mode 01 PID 0x01 and displays monitor status in a table.
/// </summary>
public sealed partial class ReadinessViewModel : ObservableObject
{
    private readonly ReadinessService _readinessService;
    private readonly IOBDIIClient _client;

    public ReadinessViewModel(
        ReadinessService readinessService,
        IOBDIIClient client)
    {
        _readinessService = readinessService ?? throw new ArgumentNullException(nameof(readinessService));
        _client = client ?? throw new ArgumentNullException(nameof(client));

        Monitors = new ObservableCollection<ReadinessMonitorViewModel>();
    }

    /// <summary>Per-monitor readiness status shown in the DataGrid.</summary>
    public ObservableCollection<ReadinessMonitorViewModel> Monitors { get; }

    [ObservableProperty]
    private bool _isReading;

    [ObservableProperty]
    private string _statusText = "Redo för Readiness";

    [ObservableProperty]
    private bool _milOn;

    [ObservableProperty]
    private int _dtcCount;

    /// <summary>True when an OBD-II session is open.</summary>
    public bool CanRead => _client.IsOpen && !IsReading;

    /// <summary>Call when the page is shown to refresh the CanRead state.</summary>
    public Task RefreshStateAsync()
    {
        OnPropertyChanged(nameof(CanRead));
        return Task.CompletedTask;
    }

    /// <summary>Reads readiness monitors (Mode 01 PID 0x01).</summary>
    [RelayCommand(CanExecute = nameof(CanRead))]
    private async Task ReadReadinessAsync()
    {
        IsReading = true;
        StatusText = "Läser Readiness…";
        Monitors.Clear();
        MilOn = false;
        DtcCount = 0;

        try
        {
            var result = await _readinessService.ReadReadinessAsync().ConfigureAwait(false);

            foreach (var m in result.Monitors)
            {
                Monitors.Add(new ReadinessMonitorViewModel(m));
            }

            MilOn = result.MilOn;
            DtcCount = result.DtcCount;

            StatusText = result.Monitors.Count > 0
                ? $"Readiness läst: {result.Monitors.Count(m => m.Tested)}/{result.Monitors.Count(m => m.Supported)} testade"
                : "Inga monitors hittades";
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

/// <summary>One row in the Readiness monitor table.</summary>
public sealed partial class ReadinessMonitorViewModel : ObservableObject
{
    public ReadinessMonitorViewModel(ReadinessMonitor monitor)
    {
        Name = monitor.Name;
        Supported = monitor.Supported;
        Tested = monitor.Tested;
        StatusText = monitor.Supported
            ? (monitor.Tested ? "Testad (OK)" : "Ej testad")
            : "Ej stödd";
    }

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private bool _supported;

    [ObservableProperty]
    private bool _tested;

    [ObservableProperty]
    private string _statusText;
}