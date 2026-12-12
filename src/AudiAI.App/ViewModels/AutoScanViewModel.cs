using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>
/// View model for the Auto-Scan page.
/// Runs a full scan of all known ECUs via <see cref="IAutoScanService"/>
/// and displays per-ECU results in a table.
/// </summary>
public sealed partial class AutoScanViewModel : ObservableObject
{
    private readonly IAutoScanService _scanService;
    private readonly IDiagnosticSessionManager _sessionManager;

    public AutoScanViewModel(
        IAutoScanService scanService,
        IDiagnosticSessionManager sessionManager)
    {
        _scanService = scanService ?? throw new ArgumentNullException(nameof(scanService));
        _sessionManager = sessionManager ?? throw new ArgumentNullException(nameof(sessionManager));

        Rows = new ObservableCollection<AutoScanRowViewModel>();
    }

    /// <summary>Per-ECU scan results shown in the DataGrid.</summary>
    public ObservableCollection<AutoScanRowViewModel> Rows { get; }

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _statusText = "Redo för Auto-Scan";

    [ObservableProperty]
    private string? _reportPath;

    /// <summary>True when a VAS 6154 session is open and ready to scan.</summary>
    public bool CanScan => !IsScanning && _sessionManager is not null && HasOpenSession;

    private bool HasOpenSession
    {
        get
        {
            // Check if there's a VAS 6154 session open
            // This is a synchronous check; the real check is async in TryGetSessionIsOpen
            // For the command CanExecute, we use a cached value updated by RefreshStateAsync
            return _hasOpenSession;
        }
    }

    private bool _hasOpenSession;

    /// <summary>Call when the page is shown to refresh the CanScan state.</summary>
    public async Task RefreshStateAsync()
    {
        _hasOpenSession = false;
        if (_sessionManager is not null)
        {
            try
            {
                _hasOpenSession = await _sessionManager.TryGetSessionIsOpen("vas6154", CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                _hasOpenSession = false;
            }
        }
        OnPropertyChanged(nameof(CanScan));
    }

    /// <summary>Starts the Auto-Scan. Runs all ECUs sequentially and updates the UI progressively.</summary>
    [RelayCommand(CanExecute = nameof(CanScan))]
    private async Task StartScanAsync()
    {
        IsScanning = true;
        Progress = 0;
        StatusText = "Startar Auto-Scan...";
        Rows.Clear();
        ReportPath = null;

        try
        {
            var result = await _scanService.RunAsync().ConfigureAwait(false);

            // Update rows from result (RunAsync already updates via progress callback if we add one)
            foreach (var r in result.Results)
            {
                Rows.Add(new AutoScanRowViewModel(r));
            }

            ReportPath = result.ReportPath;
            StatusText = $"Auto-Scan slutförd. Rapport: {result.ReportPath}";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Auto-Scan avbruten";
        }
        catch (Exception ex)
        {
            StatusText = $"Fel: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
            Progress = 1;
        }
    }
}

/// <summary>One row in the Auto-Scan result table.</summary>
public sealed partial class AutoScanRowViewModel : ObservableObject
{
    public AutoScanRowViewModel(AutoScanEcuResult result)
    {
        Address = $"0x{result.CanId:X3}";
        Name = result.Name;
        CanIdHex = $"0x{result.CanId:X3}";
        Vin = string.IsNullOrEmpty(result.Vin) ? "–" : result.Vin;
        DtcCount = result.DtcCount;
        StatusText = result.Status switch
        {
            AutoScanEcuStatus.Ok => "OK",
            AutoScanEcuStatus.Fault => $"FEL ({result.DtcCount} DTC)",
            AutoScanEcuStatus.NoResponse => "Ingen svar",
            AutoScanEcuStatus.Skipped => "Skippad",
            _ => "OKÄND"
        };
        if (!string.IsNullOrEmpty(result.Note))
        {
            StatusText += $" ({result.Note})";
        }
    }

    [ObservableProperty]
    private string _address;

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private string _canIdHex;

    [ObservableProperty]
    private string _vin;

    [ObservableProperty]
    private int _dtcCount;

    [ObservableProperty]
    private string _statusText;
}