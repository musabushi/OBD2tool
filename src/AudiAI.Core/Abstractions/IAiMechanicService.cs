using AudiAI.Core.Models;

namespace AudiAI.Core.Abstractions;

/// <summary>Everything the AI mechanic is allowed to reason about. No raw vehicle commands.</summary>
public sealed record AiMechanicRequest
{
    public required VehicleProfile Vehicle { get; init; }

    public IReadOnlyList<DtcRecord> Dtcs { get; init; } = Array.Empty<DtcRecord>();

    public IReadOnlyList<SensorReading> LiveData { get; init; } = Array.Empty<SensorReading>();

    public string? FreezeFrameText { get; init; }
}

/// <summary>
/// Result of an AI analysis. <see cref="Available"/> is false when no provider is configured,
/// which keeps the UI honest instead of showing invented advice.
/// </summary>
public sealed record AiMechanicResult(bool Available, string Summary, string? Detail = null);

/// <summary>
/// The AI mechanic. It may only analyse data it is given and can never emit vehicle commands.
/// </summary>
public interface IAiMechanicService
{
    Task<AiMechanicResult> AnalyzeAsync(AiMechanicRequest request, CancellationToken cancellationToken = default);
}
