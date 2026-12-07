namespace AudiAI.Core.Models;

/// <summary>A single measured value. Only created from a real read, never fabricated.</summary>
public sealed record SensorReading
{
    public required string Key { get; init; }

    public required double Value { get; init; }

    public required string Unit { get; init; }

    public DateTimeOffset RecordedUtc { get; init; } = DateTimeOffset.UtcNow;
}
