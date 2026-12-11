using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using AudiAI.App.Services;
using AudiAI.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AudiAI.App.ViewModels;

/// <summary>View model for the Reports page - session history and PDF reports.</summary>
public sealed partial class ReportsViewModel : ObservableObject
{
    private readonly IDbContextFactory<AudiAiDbContext> _dbFactory;
    private readonly LocalizationService _localization;
    private int _currentPage = 1;
    private const int PageSize = 20;

    public ReportsViewModel(IDbContextFactory<AudiAiDbContext> dbFactory, LocalizationService localization)
    {
        _dbFactory = dbFactory;
        _localization = localization;
        Sessions = [];
        _ = LoadSessionsAsync();
    }

    public ObservableCollection<SessionSummary> Sessions { get; }

    public string ReportText => _localization.GetString("Card_ReportsInfo");

    public int CurrentPage
    {
        get => _currentPage;
        set => SetProperty(ref _currentPage, value);
    }

    public int TotalPages { get; private set; }

    public string SearchText { get; set; } = string.Empty;

    public async Task LoadSessionsAsync()
    {
        try
        {
            await using var db = _dbFactory.CreateDbContext();
            
            var query = db.Sessions
                .Include(s => s.Dtcs)
                .Include(s => s.Measurements)
                .AsQueryable();

            // Apply search filter
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var searchLower = SearchText.ToLowerInvariant();
                query = query.Where(s => s.InterfaceId.ToLower().Contains(searchLower) 
                    || s.Dtcs.Any(d => d.Code.ToLower().Contains(searchLower)));
            }

            var totalCount = await query.CountAsync();
            TotalPages = (int)Math.Ceiling(totalCount / (double)PageSize);

            var sessions = await query
                .OrderByDescending(s => s.StartedUtc)
                .Skip((CurrentPage - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            // Load vehicles for these sessions
            var vehicleIds = sessions.Select(s => s.VehicleId).Distinct().ToList();
            var vehicles = await db.Vehicles
                .Where(v => vehicleIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id);

            Sessions.Clear();
            foreach (var session in sessions)
            {
                vehicles.TryGetValue(session.VehicleId, out var vehicle);
                Sessions.Add(new SessionSummary
                {
                    Id = session.Id,
                    Timestamp = session.StartedUtc,
                    VehicleInfo = vehicle != null
                        ? $"{vehicle.Manufacturer} {vehicle.Model} ({vehicle.ModelYear}) {vehicle.EngineCode}"
                        : _localization.GetString("Error_NoData"),
                    InterfaceName = session.InterfaceId,
                    Duration = session.EndedUtc.HasValue ? session.EndedUtc.Value - session.StartedUtc : null,
                    DtcCount = session.Dtcs.Count,
                    MeasurementCount = session.Measurements.Count,
                    OpenCommand = new RelayCommand<SessionSummary>(OpenSession),
                });
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load sessions");
        }
    }

    private void OpenSession(SessionSummary? summary)
    {
        if (summary is null)
        {
            return;
        }
        Log.Information("Open session {SessionId}", summary.Id);
    }

    [RelayCommand]
    private async Task RefreshAsync() => await LoadSessionsAsync();

    [RelayCommand]
    private async Task NextPageAsync()
    {
        if (CurrentPage < TotalPages)
        {
            CurrentPage++;
            await LoadSessionsAsync();
        }
    }

    [RelayCommand]
    private async Task PreviousPageAsync()
    {
        if (CurrentPage > 1)
        {
            CurrentPage--;
            await LoadSessionsAsync();
        }
    }

    [RelayCommand]
    private async Task ApplyFilterAsync()
    {
        CurrentPage = 1;
        await LoadSessionsAsync();
    }
}

/// <summary>Summary of a diagnostic session for the reports list.</summary>
public sealed partial class SessionSummary : ObservableObject
{
    public Guid Id { get; init; }
    public DateTimeOffset Timestamp { get; init; }
    public string VehicleInfo { get; init; } = string.Empty;
    public string InterfaceName { get; init; } = string.Empty;
    public TimeSpan? Duration { get; init; }
    public int DtcCount { get; init; }
    public int MeasurementCount { get; init; }
    public IRelayCommand OpenCommand { get; init; } = null!;
}
