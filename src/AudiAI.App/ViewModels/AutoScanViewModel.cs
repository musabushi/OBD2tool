using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Data;
using AudiAI.App.Services;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>High-level state of the Auto-Scan page. Each value has a localized label.</summary>
public enum AutoScanState
{
    /// <summary>No read context; nothing has been run.</summary>
    Idle,

    /// <summary>A read context exists and a scan can be started.</summary>
    Ready,

    /// <summary>A scan is running.</summary>
    Scanning,

    /// <summary>The last scan completed and produced a result.</summary>
    Completed,

    /// <summary>The last scan was cancelled before it finished.</summary>
    Cancelled,

    /// <summary>The last scan failed; the message is shown to the user.</summary>
    Failed
}

/// <summary>Result filter for the Auto-Scan table.</summary>
public enum AutoScanFilter
{
    All,
    Answered,
    Fault,
    NoResponse
}

/// <summary>
/// View model for the Auto-Scan page.
/// Reads the documented route of one active session via <see cref="IAutoScanService"/>
/// and displays per-ECU results in a table.
/// </summary>
public sealed partial class AutoScanViewModel : ObservableObject
{
    private readonly IAutoScanService _scanService;
    private UdsReadContext? _context;
    private string? _lastError;

    public AutoScanViewModel(
        IAutoScanService scanService,
        IDiagnosticSessionManager sessionManager,
        LocalizationService? localization = null)
    {
        _scanService = scanService ?? throw new ArgumentNullException(nameof(scanService));
        ArgumentNullException.ThrowIfNull(sessionManager);

        Text = localization ?? new LocalizationService();
        Rows = new ObservableCollection<AutoScanRowViewModel>();
        FilteredRows = CollectionViewSource.GetDefaultView(Rows);
        FilteredRows.Filter = MatchesFilter;

        Text.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != "Item[]")
            {
                return;
            }

            ApplyStatusText();
            OnPropertyChanged(nameof(StateText));
            OnPropertyChanged(nameof(ContextText));
            OnPropertyChanged(nameof(FilterAllLabel));
            OnPropertyChanged(nameof(FilterAnsweredLabel));
            OnPropertyChanged(nameof(FilterFaultLabel));
            OnPropertyChanged(nameof(FilterNoResponseLabel));
            OnPropertyChanged(nameof(EvidenceText));
            OnPropertyChanged(nameof(AnsweredCount));
            OnPropertyChanged(nameof(FaultCount));
            OnPropertyChanged(nameof(NoResponseCount));
            OnPropertyChanged(nameof(VerifiedDtcCount));
            foreach (var row in Rows)
            {
                row.RefreshText();
            }

            RefreshFilter();
        };

        ApplyStatusText();
    }

    /// <summary>Shared localization instance for this page.</summary>
    public LocalizationService Text { get; }

    /// <summary>Per-ECU scan results. The grid binds to <see cref="FilteredRows"/>.</summary>
    public ObservableCollection<AutoScanRowViewModel> Rows { get; }

    /// <summary>Filtered and searchable projection of <see cref="Rows"/>.</summary>
    public ICollectionView FilteredRows { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowStartState))]
    [NotifyPropertyChangedFor(nameof(ShowToolbar))]
    private bool isScanning;

    [ObservableProperty]
    private double progress;

    [ObservableProperty]
    private string statusText = string.Empty;

    [ObservableProperty]
    private string? reportPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScanRun))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    [NotifyPropertyChangedFor(nameof(ShowStartState))]
    [NotifyPropertyChangedFor(nameof(ShowToolbar))]
    private AutoScanResult? lastResult;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(HasScanRun))]
    private AutoScanState state = AutoScanState.Idle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterAll))]
    private AutoScanFilter filter = AutoScanFilter.All;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private bool isSimulated;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContextText))]
    private int? requestCanId;

    public bool CanScan => !IsScanning && _context is not null;

    /// <summary>True when no scan has ever produced a result in this page visit.</summary>
    public bool HasScanRun => LastResult is not null;

    /// <summary>True before the first completed scan, while the page is not scanning.</summary>
    public bool ShowStartState => !HasScanRun && !IsScanning;

    /// <summary>True only when no read context and no result exist.</summary>
    public bool IsIdle => State == AutoScanState.Idle && LastResult is null;

    /// <summary>Filters and search are only useful once a scan exists (or is running).</summary>
    public bool ShowToolbar => IsScanning || HasScanRun;

    public string StateText => State switch
    {
        AutoScanState.Ready => Text["AutoScan_StateReady"],
        AutoScanState.Scanning => Text["AutoScan_StateRunning"],
        AutoScanState.Completed => Text["AutoScan_StateCompleted"],
        AutoScanState.Failed => Text["AutoScan_StateFailed"],
        AutoScanState.Cancelled => Text["AutoScan_StateCancelled"],
        _ => Text["AutoScan_StateIdle"]
    };

    /// <summary>Where responses are read from. Never implies a verified vehicle identity.</summary>
    public string ContextText => RequestCanId is not { } canId
        ? Text["AutoScan_RouteUnavailable"]
        : Text.GetString(IsSimulated ? "AutoScan_ContextSimulated" : "AutoScan_ContextSession", canId);

    public string FilterAllLabel => Text["AutoScan_FilterAll"];

    public string FilterAnsweredLabel => Text["AutoScan_FilterAnswered"];

    public string FilterFaultLabel => Text["AutoScan_FilterFault"];

    public string FilterNoResponseLabel => Text["AutoScan_FilterNoResponse"];

    public string EvidenceText => Text["AutoScan_Evidence"];

    public bool IsFilterAll => Filter == AutoScanFilter.All;

    public bool IsFilterAnswered => Filter == AutoScanFilter.Answered;

    public bool IsFilterFault => Filter == AutoScanFilter.Fault;

    public bool IsFilterNoResponse => Filter == AutoScanFilter.NoResponse;

    /// <summary>ECUs that answered (positive response), regardless of DTC presence.</summary>
    public int AnsweredCount => Rows.Count(row => row.Status is AutoScanEcuStatus.Ok
        or AutoScanEcuStatus.Fault or AutoScanEcuStatus.Responded);

    public int FaultCount => Rows.Count(row => row.Status == AutoScanEcuStatus.Fault);

    public int NoResponseCount => Rows.Count(row => row.Status == AutoScanEcuStatus.NoResponse);

    /// <summary>Sum of DTCs from ECUs whose DTC read actually succeeded.</summary>
    public int VerifiedDtcCount => Rows.Sum(row => row.VerifiedDtcCount ?? 0);

    /// <summary>True when a completed scan produced no rows at all.</summary>
    public bool ShowEmptyState => !IsScanning && HasScanRun && Rows.Count == 0;

    /// <summary>True when rows exist but none match the current filter/search.</summary>
    public bool ShowNoMatch => Rows.Count > 0 && !FilteredRows.Cast<object>().Any();

    internal DiagnosticWorkspace? Workspace { private get; set; }

    internal void ResetWorkspace()
    {
        _context = null;
        LastResult = null;
        Rows.Clear();
        ReportPath = null;
        Progress = 0;
        IsSimulated = false;
        RequestCanId = null;
        State = AutoScanState.Idle;
        _lastError = null;
        ApplyStatusText();
        RefreshFilter();
        RaiseSummaryChanged();
        OnPropertyChanged(nameof(CanScan));
        StartScanCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Call when the page is shown to refresh the CanScan state.</summary>
    public async Task RefreshStateAsync()
    {
        if (IsScanning) return;
        var work = Workspace?.Capture() ?? default;
        if (Workspace is not null && work.Session is null)
        {
            ResetWorkspace();
            return;
        }

        _context = null;
        try
        {
            var discovered = await _scanService.FindReadContextAsync(work.Token);
            if (!work.IsCurrent) return;
            _context = Workspace is null || discovered?.Source.SessionId == work.Session?.Id ? discovered : null;
            if (LastResult?.Source?.SessionId != _context?.Source.SessionId || _context is null)
            {
                LastResult = null;
                Rows.Clear();
                ReportPath = null;
                State = AutoScanState.Idle;
            }

            if (_context is { } context)
            {
                IsSimulated = context.Source.Route.IsSimulated;
                RequestCanId = context.Source.Route.RequestCanId;
                if (LastResult is null)
                {
                    State = AutoScanState.Ready;
                }
            }
            else
            {
                IsSimulated = false;
                RequestCanId = null;
                if (LastResult is null)
                {
                    State = AutoScanState.Idle;
                }
            }

            ApplyStatusText();
        }
        catch (Exception ex)
        {
            if (!work.IsCurrent) return;
            _lastError = ex.Message;
            State = AutoScanState.Failed;
            ApplyStatusText();
        }

        OnPropertyChanged(nameof(CanScan));
        OnPropertyChanged(nameof(HasScanRun));
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(ShowEmptyState));
        StartScanCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanScan), IncludeCancelCommand = true)]
    private async Task StartScanAsync(CancellationToken cancellationToken)
    {
        if (_context is not { } context || IsScanning) return;
        var work = Workspace?.Capture() ?? default;
        if (Workspace is not null && context.Source.SessionId != work.Session?.Id) return;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(work.Token, cancellationToken);
        LastResult = null;
        IsScanning = true;
        State = AutoScanState.Scanning;
        OnPropertyChanged(nameof(CanScan));
        OnPropertyChanged(nameof(HasScanRun));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(ShowNoMatch));
        StartScanCommand.NotifyCanExecuteChanged();
        Progress = 0;
        _lastError = null;
        ApplyStatusText();
        Rows.Clear();
        RaiseSummaryChanged();
        ReportPath = null;

        try
        {
            var result = await _scanService.RunAsync(context, linked.Token);
            if (!work.IsCurrent) return;
            linked.Token.ThrowIfCancellationRequested();
            if (Workspace is not null && result.Source?.SessionId != work.Session?.Id)
            {
                ResetWorkspace();
                return;
            }

            foreach (var row in result.Results)
            {
                Rows.Add(new AutoScanRowViewModel(row, Text));
            }

            ReportPath = result.ReportPath;
            LastResult = result;
            State = AutoScanState.Completed;
            ApplyStatusText();
        }
        catch (OperationCanceledException)
        {
            if (work.IsCurrent)
            {
                State = AutoScanState.Cancelled;
                ApplyStatusText();
            }
        }
        catch (Exception ex)
        {
            if (!work.IsCurrent) return;
            _lastError = ex.Message;
            State = AutoScanState.Failed;
            ApplyStatusText();
        }
        finally
        {
            IsScanning = false;
            OnPropertyChanged(nameof(CanScan));
            OnPropertyChanged(nameof(HasScanRun));
            OnPropertyChanged(nameof(ShowEmptyState));
            StartScanCommand.NotifyCanExecuteChanged();
            if (work.IsCurrent) Progress = 1;
            RefreshFilter();
            RaiseSummaryChanged();
        }
    }

    [RelayCommand]
    private void SetFilter(string? value)
    {
        if (!Enum.TryParse<AutoScanFilter>(value, ignoreCase: true, out var next))
        {
            return;
        }

        Filter = next;
        OnPropertyChanged(nameof(IsFilterAnswered));
        OnPropertyChanged(nameof(IsFilterFault));
        OnPropertyChanged(nameof(IsFilterNoResponse));
        RefreshFilter();
    }

    partial void OnSearchTextChanged(string value)
    {
        RefreshFilter();
    }

    private void RefreshFilter()
    {
        FilteredRows.Refresh();
        OnPropertyChanged(nameof(ShowNoMatch));
    }

    private void ApplyStatusText()
    {
        StatusText = State switch
        {
            AutoScanState.Ready => Text["AutoScan_Ready"],
            AutoScanState.Scanning => Text["AutoScan_Starting"],
            AutoScanState.Completed => Text["AutoScan_Completed"],
            AutoScanState.Cancelled => Text["AutoScan_Cancelled"],
            AutoScanState.Failed when !string.IsNullOrWhiteSpace(_lastError) =>
                Text.GetString("AutoScan_Failed", _lastError),
            AutoScanState.Failed => Text["AutoScan_StateFailed"],
            AutoScanState.Idle => Text["AutoScan_Idle"],
            _ => Text["AutoScan_Ready"]
        };
    }

    private void RaiseSummaryChanged()
    {
        OnPropertyChanged(nameof(AnsweredCount));
        OnPropertyChanged(nameof(FaultCount));
        OnPropertyChanged(nameof(NoResponseCount));
        OnPropertyChanged(nameof(VerifiedDtcCount));
    }

    private bool MatchesFilter(object item)
    {
        if (item is not AutoScanRowViewModel row)
        {
            return false;
        }

        var matchesFilter = Filter switch
        {
            AutoScanFilter.Answered => row.Status is AutoScanEcuStatus.Ok
                or AutoScanEcuStatus.Fault or AutoScanEcuStatus.Responded,
            AutoScanFilter.Fault => row.Status == AutoScanEcuStatus.Fault,
            AutoScanFilter.NoResponse => row.Status == AutoScanEcuStatus.NoResponse,
            _ => true
        };

        if (!matchesFilter)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        var term = SearchText.Trim();
        return row.Address.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.Vin.Contains(term, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>One row in the Auto-Scan result table.</summary>
public sealed partial class AutoScanRowViewModel : ObservableObject
{
    private readonly AutoScanEcuResult _result;
    private readonly LocalizationService _text;

    public AutoScanRowViewModel(AutoScanEcuResult result, LocalizationService? localization = null)
    {
        _result = result;
        _text = localization ?? new LocalizationService();
        Address = $"0x{result.CanId:X3}";
        Name = result.Name;
        CanIdHex = $"0x{result.CanId:X3}";
        Vin = string.IsNullOrEmpty(result.Vin) ? "–" : result.Vin;
        HasVin = !string.IsNullOrEmpty(result.Vin);
        DtcCount = result.VerifiedDtcCount;
    }

    public AutoScanEcuStatus Status => _result.Status;

    public bool HasVin { get; }

    /// <summary>Verified DTC count, or null when the DTC read did not succeed.</summary>
    public int? VerifiedDtcCount => _result.VerifiedDtcCount;

    public string StatusText
    {
        get
        {
            var label = Status switch
            {
                AutoScanEcuStatus.Ok => _text["AutoScan_StatusOk"],
                AutoScanEcuStatus.Fault => _text.GetString("AutoScan_StatusFault", _result.VerifiedDtcCount ?? 0),
                AutoScanEcuStatus.NoResponse => _text["EcuStatus_NoResponse"],
                AutoScanEcuStatus.Responded => _text["EcuStatus_Verified"],
                AutoScanEcuStatus.Unsupported => _text["EcuStatus_Unsupported"],
                AutoScanEcuStatus.CommunicationError => _text["EcuStatus_CommError"],
                AutoScanEcuStatus.Skipped => _text["EcuStatus_Skipped"],
                _ => _text["Dtc_StatusUnknown"]
            };

            return string.IsNullOrWhiteSpace(_result.Note) ? label : $"{label} ({_result.Note})";
        }
    }

    /// <summary>Evidence for the DTC column: only a successful read may claim a count.</summary>
    public string DtcText => VerifiedDtcCount is { } count
        ? _text.GetString("EcuStatus_DtcRead", count)
        : _text["EcuStatus_DtcNotRead"];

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

    /// <summary>Re-raises localized members after a language switch.</summary>
    public void RefreshText()
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(DtcText));
    }
}
