using AudiAI.Core.Abstractions;

namespace AudiAI.Reporting;

/// <summary>
/// Honest placeholder for PDF reporting. It reports that the feature does not exist yet
/// instead of writing a file that looks like a report.
/// </summary>
public sealed class UnavailableReportGenerator : IReportGenerator
{
    public Task<ReportResult> GenerateAsync(
        ReportRequest request,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new ReportResult(
            Success: false,
            Message: "PDF-rapporter implementeras i fas 8."));
    }
}
