using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;

namespace AudiAI.App.ViewModels;

/// <summary>View model for the Reports page - session history and PDF reports.</summary>
public sealed partial class ReportsViewModel : ObservableObject
{
    public ReportsViewModel()
    {
        Sessions = [];
        // Placeholder data for now - database integration will be added in Phase 8
        Sessions.Add(new SessionSummary
        {
            Id = Guid.NewGuid(),
            Timestamp = DateTimeOffset.Now.AddDays(-1),
            VehicleInfo = "Audi A3 8P 2007 1.6 MPI BGU",
            InterfaceName = "j2534:MongoosePro JLR",
            Duration = TimeSpan.FromMinutes(45),
            DtcCount = 2,
            MeasurementCount = 150,
            OpenCommand = new RelayCommand<SessionSummary>(OpenSession),
        });
        Sessions.Add(new SessionSummary
        {
            Id = Guid.NewGuid(),
            Timestamp = DateTimeOffset.Now.AddDays(-3),
            VehicleInfo = "Audi A3 8P 2007 1.6 MPI BGU",
            InterfaceName = "j2534:MongoosePro JLR",
            Duration = TimeSpan.FromMinutes(30),
            DtcCount = 0,
            MeasurementCount = 120,
            OpenCommand = new RelayCommand<SessionSummary>(OpenSession),
        });
    }

    public ObservableCollection<SessionSummary> Sessions { get; }

    public string ReportText => "PDF-rapporter implementeras i fas 8.";

    private void OpenSession(SessionSummary? summary)
    {
        if (summary is null)
        {
            return;
        }
        Log.Information("Open session {SessionId}", summary.Id);
    }

    [RelayCommand]
    private void RefreshAsync()
    {
        // Placeholder - database integration will be added in Phase 8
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
