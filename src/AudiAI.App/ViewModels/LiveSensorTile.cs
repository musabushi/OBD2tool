using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>One sensor tile on the Livedata page. Values are only ever set from a fresh reading.</summary>
public sealed partial class LiveSensorTile : ObservableObject
{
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
