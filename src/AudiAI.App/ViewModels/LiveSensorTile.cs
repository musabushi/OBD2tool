using AudiAI.App.Services;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>One sensor tile on the Livedata page. Values are only ever set from a fresh reading.</summary>
public sealed partial class LiveSensorTile : ObservableObject
{
    /// <summary>Ring buffer length: 120 points = 4 minutes at the 2 s poll interval.</summary>
    public const int MaxHistoryPoints = 120;

    private readonly LocalizationService _text;

    public LiveSensorTile(SensorDefinition sensor, LocalizationService? localization = null)
    {
        Sensor = sensor;
        _text = localization ?? new LocalizationService();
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
        StatusText = Describe(reading.Status);
    }

    /// <summary>Re-raises the localized status text without touching the value.</summary>
    public void RefreshText() => StatusText = Describe(Status);

    private string Describe(ReadingStatus status) => status switch
    {
        ReadingStatus.Live => _text["Battery_Live"],
        ReadingStatus.Unsupported => _text["Status_Unsupported"],
        ReadingStatus.Disconnected => _text["Status_Disconnected"],
        _ => _text["Status_Error"]
    };
}
