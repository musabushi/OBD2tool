using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using AudiAI.App.Services;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>State of the last fault-code read on the Diagnostics page.</summary>
public enum FaultReadState
{
    /// <summary>No successful read has produced a result yet.</summary>
    NotRead,

    /// <summary>A successful read returned one or more DTCs.</summary>
    Live,

    /// <summary>A successful read returned zero DTCs.</summary>
    Empty,

    /// <summary>The read failed; the service message is shown.</summary>
    Failed
}

/// <summary>DTC status filter.</summary>
public enum FaultFilter
{
    All,
    Stored,
    Pending,
    Permanent
}

/// <summary>
/// The Diagnostics page: read-only UDS (VIN via 0x22 0xF190 and DTCs via 0x19 0x02) over the
/// session the user already opened. It attaches to that session only, never opens a
/// connection, and refuses every write service locally.
/// </summary>
public sealed partial class DiagnosticsViewModel : ObservableObject
{
    private readonly UdsService _service;
    private string? _failureMessage;

    public DiagnosticsViewModel(
        UdsService service,
        IReadOnlyList<UdsEcuAddress>? ecus = null,
        LocalizationService? localization = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        Text = localization ?? new LocalizationService();
        Ecus = ecus ?? UdsCatalogue.Ecus;
        SelectedEcu = Ecus.FirstOrDefault();

        Dtcs = new ObservableCollection<DtcRowViewModel>();
        FilteredDtcs = CollectionViewSource.GetDefaultView(Dtcs);
        FilteredDtcs.Filter = MatchesFilter;

        Text.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != "Item[]")
            {
                return;
            }

            ApplyStatusText();
            OnPropertyChanged(nameof(ReadStateText));
            OnPropertyChanged(nameof(CanRead));
            foreach (var row in Dtcs)
            {
                row.RefreshText();
            }

            FilteredDtcs.Refresh();
        };

        ApplyStatusText();
    }

    /// <summary>Shared localization instance for this page.</summary>
    public LocalizationService Text { get; }

    /// <summary>Physical UDS addresses from the catalogue (all marked unverified).</summary>
    public IReadOnlyList<UdsEcuAddress> Ecus { get; }

    [ObservableProperty]
    private UdsEcuAddress? selectedEcu;

    [ObservableProperty]
    private bool isReading;

    /// <summary>True only when a session is already open; enables the read buttons.</summary>
    public bool CanRead => (Workspace?.HasSession ?? _service.IsOpen) && !IsReading;

    [ObservableProperty]
    private string vinText = "–";

    [ObservableProperty]
    private string statusText = string.Empty;

    /// <summary>DTCs from the last successful 0x19 0x02 read; empty otherwise.</summary>
    public ObservableCollection<DtcRowViewModel> Dtcs { get; }

    /// <summary>Filtered and searchable projection of <see cref="Dtcs"/>.</summary>
    public ICollectionView FilteredDtcs { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRead))]
    [NotifyPropertyChangedFor(nameof(ReadStateText))]
    [NotifyPropertyChangedFor(nameof(ShowNotRead))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    private FaultReadState readState = FaultReadState.NotRead;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterAll))]
    private FaultFilter filter = FaultFilter.All;

    [ObservableProperty]
    private string searchText = string.Empty;

    public bool HasRead => ReadState is FaultReadState.Live or FaultReadState.Empty;

    public bool ShowNotRead => !HasRead && !IsReading;

    public bool ShowEmptyState => HasRead && Dtcs.Count == 0;

    public bool ShowNoMatch => Dtcs.Count > 0 && !FilteredDtcs.Cast<object>().Any();

    public bool IsFilterAll => Filter == FaultFilter.All;

    public bool IsFilterStored => Filter == FaultFilter.Stored;

    public bool IsFilterPending => Filter == FaultFilter.Pending;

    public bool IsFilterPermanent => Filter == FaultFilter.Permanent;

    public string ReadStateText => ReadState switch
    {
        FaultReadState.Live => Text["FaultCodes_StateLive"],
        FaultReadState.Empty => Text["FaultCodes_StateEmpty"],
        FaultReadState.Failed => Text["FaultCodes_StateError"],
        _ => Text["FaultCodes_StateNotRead"]
    };

    public int TotalCount => Dtcs.Count;

    public int StoredCount => Dtcs.Count(row => row.Status == DtcStatus.Stored);

    public int PendingCount => Dtcs.Count(row => row.Status == DtcStatus.Pending);

    public int PermanentCount => Dtcs.Count(row => row.Status == DtcStatus.Permanent);

    internal DiagnosticWorkspace? Workspace { private get; set; }

    internal void ResetWorkspace()
    {
        VinText = "–";
        Dtcs.Clear();
        ReadState = FaultReadState.NotRead;
        _failureMessage = null;
        RefreshFilter();
        RaiseCountsChanged();
        OnPropertyChanged(nameof(CanRead));
        ApplyStatusText();
    }

    /// <summary>Called when the page is shown. No diagnostic request is sent.</summary>
    public async Task RefreshStateAsync()
    {
        if (Workspace is null) await _service.AttachAsync();
        if (!CanRead) ResetWorkspace();
        OnPropertyChanged(nameof(CanRead));
        ApplyStatusText();
    }

    private async Task<UdsReadContext?> FindCurrentRouteAsync(DiagnosticWork work, int canId)
    {
        if (!work.IsCurrent || work.Session?.UdsReadRoute?.RequestCanId != canId)
        {
            return null;
        }
        var context = await _service.FindReadContextAsync(work.Token);
        return context?.Source.SessionId == work.Session.Id && work.IsCurrent ? context : null;
    }

    [RelayCommand]
    public async Task ReadUdsVinAsync()
    {
        var canId = SelectedEcu?.CanId ?? UdsService.EngineCanId;
        var work = Workspace?.Capture() ?? default;
        ReadResult<string> result;
        try
        {
            if (Workspace is null)
                result = await _service.ReadVinUdsAsync(canId);
            else if (await FindCurrentRouteAsync(work, canId) is { } route)
                result = await _service.ReadVinUdsAsync(route, cancellationToken: work.Token);
            else
                result = ReadResult<string>.Unsupported(Text["FaultCodes_RouteUnavailable"]);
        }
        catch (OperationCanceledException) when (!work.IsCurrent)
        {
            return;
        }

        if (!work.IsCurrent || (SelectedEcu?.CanId ?? UdsService.EngineCanId) != canId) return;

        VinText = result.Status switch
        {
            ReadingStatus.Live => result.Value ?? "–",
            ReadingStatus.Unsupported => Text["Status_Unsupported"],
            ReadingStatus.Disconnected => "–",
            _ => Text["Status_Error"]
        };

        StatusText = result.Status switch
        {
            ReadingStatus.Live => Text.GetString("FaultCodes_VinRead", SelectedEcu?.Name ?? "ECU"),
            ReadingStatus.Disconnected => Text["FaultCodes_Disconnected"],
            _ => result.Message
        };
    }

    [RelayCommand]
    public async Task ReadUdsDtcsAsync()
    {
        if (IsReading)
        {
            return;
        }

        var canId = SelectedEcu?.CanId ?? UdsService.EngineCanId;
        var work = Workspace?.Capture() ?? default;
        IsReading = true;
        OnPropertyChanged(nameof(CanRead));
        OnPropertyChanged(nameof(ShowNotRead));

        ReadResult<IReadOnlyList<DtcRecord>> result;
        try
        {
            if (Workspace is null)
                result = await _service.ReadDtcsUdsAsync(mask: 0xFF, canId: canId);
            else if (await FindCurrentRouteAsync(work, canId) is { } route)
                result = await _service.ReadDtcsUdsAsync(route, cancellationToken: work.Token);
            else
                result = ReadResult<IReadOnlyList<DtcRecord>>.Unsupported(Text["FaultCodes_RouteUnavailable"]);
        }
        catch (OperationCanceledException) when (!work.IsCurrent)
        {
            return;
        }
        finally
        {
            IsReading = false;
            OnPropertyChanged(nameof(CanRead));
            OnPropertyChanged(nameof(ShowNotRead));
        }

        if (!work.IsCurrent || (SelectedEcu?.CanId ?? UdsService.EngineCanId) != canId) return;
        Dtcs.Clear();

        if (result.Status == ReadingStatus.Live)
        {
            foreach (var dtc in result.Value ?? [])
            {
                // Description comes from the local DTC catalogue, never from the vehicle in this step.
                var description = DtcCatalogue.Lookup(dtc.Code);
                Dtcs.Add(new DtcRowViewModel(dtc with { Description = description }, Text));
            }

            _failureMessage = null;
            ReadState = Dtcs.Count == 0 ? FaultReadState.Empty : FaultReadState.Live;
        }
        else
        {
            _failureMessage = result.Message;
            ReadState = result.Status == ReadingStatus.Disconnected
                ? FaultReadState.NotRead
                : FaultReadState.Failed;
        }

        RefreshFilter();
        RaiseCountsChanged();
        ApplyStatusText();
    }

    [RelayCommand]
    private void SetFilter(string? value)
    {
        if (!Enum.TryParse<FaultFilter>(value, ignoreCase: true, out var next))
        {
            return;
        }

        Filter = next;
        OnPropertyChanged(nameof(IsFilterStored));
        OnPropertyChanged(nameof(IsFilterPending));
        OnPropertyChanged(nameof(IsFilterPermanent));
        RefreshFilter();
    }

    partial void OnSearchTextChanged(string value) => RefreshFilter();

    private void RefreshFilter()
    {
        FilteredDtcs.Refresh();
        OnPropertyChanged(nameof(ShowNoMatch));
    }

    private void RaiseCountsChanged()
    {
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(StoredCount));
        OnPropertyChanged(nameof(PendingCount));
        OnPropertyChanged(nameof(PermanentCount));
        OnPropertyChanged(nameof(HasRead));
        OnPropertyChanged(nameof(ShowNotRead));
        OnPropertyChanged(nameof(ShowEmptyState));
    }

    private void ApplyStatusText()
    {
        StatusText = ReadState switch
        {
            FaultReadState.Live => Text.GetString(
                "FaultCodes_DtcsRead", Dtcs.Count, SelectedEcu?.Name ?? "ECU"),
            FaultReadState.Empty => Text["FaultCodes_NoDtcs"],
            FaultReadState.Failed when !string.IsNullOrWhiteSpace(_failureMessage) => _failureMessage!,
            _ => CanRead ? Text["FaultCodes_Connected"] : Text["FaultCodes_Disconnected"]
        };
    }

    private bool MatchesFilter(object item)
    {
        if (item is not DtcRowViewModel row)
        {
            return false;
        }

        var matches = Filter switch
        {
            FaultFilter.Stored => row.Status == DtcStatus.Stored,
            FaultFilter.Pending => row.Status == DtcStatus.Pending,
            FaultFilter.Permanent => row.Status == DtcStatus.Permanent,
            _ => true
        };

        if (!matches)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        var term = SearchText.Trim();
        return row.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.Description.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.StatusText.Contains(term, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>One DTC row with localized status and a severity derived only from the DTC status.</summary>
public sealed class DtcRowViewModel : ObservableObject
{
    private readonly DtcRecord _record;
    private readonly LocalizationService _text;

    public DtcRowViewModel(DtcRecord record, LocalizationService text)
    {
        _record = record;
        _text = text;
    }

    public string Code => _record.Code;

    public string Description => string.IsNullOrWhiteSpace(_record.Description)
        ? _text["FaultCodes_NoDescription"]
        : _record.Description;

    public DtcStatus Status => _record.Status;

    /// <summary>Raw UDS status byte, when the read produced one.</summary>
    public string EvidenceText => _record.UdsStatusHex ?? "–";

    public string EcuText => string.IsNullOrWhiteSpace(_record.Ecu) ? "–" : _record.Ecu;

    public string StatusText => Status switch
    {
        DtcStatus.Stored => _text["Dtc_StatusStored"],
        DtcStatus.Pending => _text["Dtc_StatusPending"],
        DtcStatus.Permanent => _text["Dtc_StatusPermanent"],
        _ => _text["Dtc_StatusUnknown"]
    };

    public void RefreshText()
    {
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(StatusText));
    }
}
