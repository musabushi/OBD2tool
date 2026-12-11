using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>One sensor tile on the Livedata page. Values are only ever set from a fresh reading.</summary>
public sealed partial class LiveSensorTile : ObservableObject
{
    /// <summary>Ring buffer length: 120 points = 4 minutes at the 2 s poll interval.</summary>
    public const int MaxHistoryPoints = 120;

    public LiveSensorTile(SensorDefinition sensor)
    {
        Sensor = sensor;
    }

    public SensorDefinition Sensor { get; }

    public string Key => Sensor.Key;

    public string DisplayName => Sensor.DisplayName;

    public string Unit => Sensor.Unit;

    public string Source => Sensor.Source;

    [ObservableProperty]
    private string valueText = "–";

    [ObservableProperty]
    private string statusText = "Frånkopplad";

    [ObservableProperty]
    private ReadingStatus status = ReadingStatus.Disconnected;

    /// <summary>Live values only, oldest first, capped at <see cref="MaxHistoryPoints"/>.</summary>
    public Queue<(DateTimeOffset Utc, double Value)> History { get; } = new();

    /// <summary>Adds one live point and drops the oldest when the buffer is full.</summary>
    public void AppendHistory(DateTimeOffset utc, double value)
    {
        History.Enqueue((utc, value));
        while (History.Count > MaxHistoryPoints)
        {
            History.Dequeue();
        }
    }

    /// <summary>Applies a fresh reading. <paramref name="valueText"/> is the pre-formatted value
    /// ("N/A" for unsupported, "–" when there is no value).</summary>
    public void Apply(LiveSensorReading reading, string valueText)
    {
        Status = reading.Status;
        ValueText = valueText;
        StatusText = reading.Status switch
        {
            ReadingStatus.Live => "Live",
            ReadingStatus.Unsupported => "Stöds ej",
            ReadingStatus.Disconnected => "Frånkopplad",
            _ => "Fel"
        };
    }
}
