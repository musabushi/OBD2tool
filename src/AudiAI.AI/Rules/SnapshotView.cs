using System.Globalization;
using AudiAI.Core.Models;

namespace AudiAI.AI.Rules;

/// <summary>
/// Read-only view over the live values in a request. The last value per key wins, so a rule
/// can never be strengthened by a value that is not in the request. Missing keys return null.
/// </summary>
internal sealed class SnapshotView
{
    private static readonly CultureInfo Swedish = CultureInfo.GetCultureInfo("sv-SE");

    private readonly Dictionary<string, SensorReading> _readings = new(StringComparer.OrdinalIgnoreCase);

    public SnapshotView(IEnumerable<SensorReading> readings)
    {
        foreach (var reading in readings)
        {
            if (!string.IsNullOrWhiteSpace(reading.Key))
            {
                _readings[reading.Key] = reading;
            }
        }
    }

    public double? Value(string key) =>
        _readings.TryGetValue(key, out var reading) ? reading.Value : null;

    public bool Has(string key) => _readings.ContainsKey(key);

    public static string Format(double value) => value.ToString("0.0", Swedish);
}
