using AudiAI.Core.Models;

namespace AudiAI.Core.Abstractions;

public sealed record ReportRequest
{
    public required string Title { get; init; }

    public required VehicleProfile Vehicle { get; init; }

    public IReadOnlyList<DtcRecord> Dtcs { get; init; } = Array.Empty<DtcRecord>();

    public IReadOnlyList<SensorReading> Measurements { get; init; } = Array.Empty<SensorReading>();

    public string? AiSummary { get; init; }
}

public sealed record ReportResult(bool Success, string Message, string? OutputPath = null);

/// <summary>PDF workshop report generation. Implemented in a later phase.</summary>
public interface IReportGenerator
{
    Task<ReportResult> GenerateAsync(
        ReportRequest request,
        string outputPath,
        CancellationToken cancellationToken = default);
}
