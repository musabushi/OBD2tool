namespace AudiAI.Core.Models;

/// <summary>
/// One sensor's latest live reading. Only created from a real ECU answer; a reading without
/// <see cref="ReadingStatus.Live"/> carries no <see cref="Value"/> so nothing stale is shown.
/// </summary>
public sealed record LiveSensorReading(
    string Key,
    string DisplayName,
    string Unit,
    int? ObdPid,
    ReadingStatus Status,
    double? Value,
    string Message,
    DateTimeOffset ReadAtUtc)
{
    /// <summary>Builds a reading for <paramref name="sensor"/> from a decode outcome.</summary>
    public static LiveSensorReading FromSensor(
        SensorDefinition sensor, ReadingStatus status, double? value, string message) =>
        new(
            sensor.Key,
            sensor.DisplayName,
            sensor.Unit,
            sensor.ObdPid,
            status,
            status == ReadingStatus.Live ? value : null,
            message,
            DateTimeOffset.UtcNow);
}
