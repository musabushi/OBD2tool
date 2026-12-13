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
/// Reads the documented route of one active session via <see cref="IAutoScanService"/>
/// and displays per-ECU results in a table.
/// </summary>
public sealed partial class AutoScanViewModel : ObservableObject
{
    private readonly IAutoScanService _scanService;
    private UdsReadContext? _context;

    public AutoScanViewModel(
        IAutoScanService scanService,
        IDiagnosticSessionManager sessionManager)
    {
        _scanService = scanService ?? throw new ArgumentNullException(nameof(scanService));
        ArgumentNullException.ThrowIfNull(sessionManager);

        Rows = new ObservableCollection<AutoScanRowViewModel>();
    }

    /// <summary>Per-ECU scan results shown in the DataGrid.</summary>
    public ObservableCollection<AutoScanRowViewModel> Rows { get; }

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _statusText = "Ingen öppen VAS-session";

    [ObservableProperty]
    private string? _reportPath;

    [ObservableProperty]
    private AutoScanResult? _lastResult;

    public bool CanScan => !IsScanning && _context is not null;

    /// <summary>Call when the page is shown to refresh the CanScan state.</summary>
    public async Task RefreshStateAsync()
    {
        if (IsScanning) return;
        _context = null;
        try
        {
            _context = await _scanService.FindReadContextAsync();
            if (LastResult?.Source?.SessionId != _context?.Source.SessionId || _context is null)
            {
                LastResult = null;
                Rows.Clear();
                ReportPath = null;
            }
            StatusText = _context is null ? "Ingen tillgänglig UDS-rutt" :
                $"{(_context.Source.Route.IsSimulated ? "Simulator" : "Diagnossession")} · 0x{_context.Source.Route.RequestCanId:X3}";
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
        }
        OnPropertyChanged(nameof(CanScan));
        StartScanCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanScan))]
    private async Task StartScanAsync()
    {
        if (_context is not { } context || IsScanning) return;
        LastResult = null;
        IsScanning = true;
        OnPropertyChanged(nameof(CanScan));
        StartScanCommand.NotifyCanExecuteChanged();
        Progress = 0;
        StatusText = "Startar Auto-Scan...";
        Rows.Clear();
        ReportPath = null;

        try
        {
            var result = await _scanService.RunAsync(context);

            // Update rows from result (RunAsync already updates via progress callback if we add one)
            foreach (var r in result.Results)
            {
                Rows.Add(new AutoScanRowViewModel(r));
            }

            ReportPath = result.ReportPath;
            LastResult = result;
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
            OnPropertyChanged(nameof(CanScan));
            StartScanCommand.NotifyCanExecuteChanged();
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
        DtcCount = result.VerifiedDtcCount;
        StatusText = result.Status switch
        {
            AutoScanEcuStatus.Ok => "OK",
            AutoScanEcuStatus.Fault => $"FEL ({result.DtcCount} DTC)",
            AutoScanEcuStatus.NoResponse => "Inget svar",
            AutoScanEcuStatus.Responded => "Svar mottaget",
            AutoScanEcuStatus.Unsupported => "Stöd saknas",
            AutoScanEcuStatus.CommunicationError => "Kommunikationsfel",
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
    private int? _dtcCount;

    [ObservableProperty]
    private string _statusText;
}
