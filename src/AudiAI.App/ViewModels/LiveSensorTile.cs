using AudiAI.App.Services;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>
/// Presentation state of one sensor tile. It separates what the UI may show from the
/// transport-level <see cref="ReadingStatus"/>: a disconnected page is not an error, an
/// unanswered PID is not a fault, and simulated data is never presented as measured data.
/// </summary>
public enum SensorPresentationState
{
    /// <summary>No open session; nothing was requested.</summary>
    Disconnected,

    /// <summary>A session is open but this sensor has not been read yet.</summary>
    NotRequested,

    /// <summary>A read is in flight for this sensor.</summary>
    Loading,

    /// <summary>The ECU answered negatively: the PID is not supported.</summary>
    Unsupported,

    /// <summary>The ECU did not answer this PID in the current protocol.</summary>
    Unavailable,

    /// <summary>A genuine communication failure while a session was open.</summary>
    Error,

    /// <summary>A fresh measured value.</summary>
    Live,

    /// <summary>A fresh value from the simulator, never presented as measured.</summary>
    Simulated
}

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
        StatusText = Describe(PresentationState);
    }

    public SensorDefinition Sensor { get; }

    public string Key => Sensor.Key;

    public string DisplayName => Sensor.DisplayName;

    public string Unit => Sensor.Unit;

    public string Source => Sensor.Source;

    [ObservableProperty]
    private string valueText = "–";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasValue))]
    private double? numericValue;

    public bool HasValue => NumericValue.HasValue;

    public MeasurementProvenance Provenance => PresentationState switch
    {
        SensorPresentationState.Simulated => MeasurementProvenance.Simulated,
        SensorPresentationState.Live => MeasurementProvenance.PhysicallyVerified,
        _ => MeasurementProvenance.UnknownProvenance
    };

    [ObservableProperty]
    private string statusText = "Frånkopplad";

    [ObservableProperty]
    private ReadingStatus status = ReadingStatus.Disconnected;

    /// <summary>What the tile may claim: disconnected, not requested, loading, unsupported,
    /// unavailable, real error, live or simulated.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Provenance))]
    private SensorPresentationState presentationState = SensorPresentationState.Disconnected;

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
    public void Apply(LiveSensorReading reading, string valueText, bool simulated = false)
    {
        Status = reading.Status;
        PresentationState = Map(reading.Status, simulated);
        NumericValue = reading.Status == ReadingStatus.Live ? reading.Value : null;
        ValueText = valueText;
        StatusText = Describe(PresentationState);
    }

    /// <summary>Marks the tile as being read right now, without touching its value.</summary>
    public void MarkLoading()
    {
        if (PresentationState is not (SensorPresentationState.Loading or SensorPresentationState.Live
            or SensorPresentationState.Simulated))
        {
            PresentationState = SensorPresentationState.Loading;
            StatusText = Describe(PresentationState);
        }
    }

    /// <summary>Returns the tile to the disconnected presentation and clears its value.</summary>
    public void Reset()
    {
        Status = ReadingStatus.Disconnected;
        PresentationState = SensorPresentationState.Disconnected;
        NumericValue = null;
        ValueText = "–";
        StatusText = Describe(PresentationState);
    }

    /// <summary>Re-raises the localized status text without touching the value.</summary>
    public void RefreshText() => StatusText = Describe(PresentationState);

    private static SensorPresentationState Map(ReadingStatus status, bool simulated) => status switch
    {
        ReadingStatus.Live when simulated => SensorPresentationState.Simulated,
        ReadingStatus.Live => SensorPresentationState.Live,
        ReadingStatus.Unsupported => SensorPresentationState.Unsupported,
        ReadingStatus.NoResponse => SensorPresentationState.Unavailable,
        ReadingStatus.Disconnected => SensorPresentationState.Disconnected,
        _ => SensorPresentationState.Error
    };

    private string Describe(SensorPresentationState state) => state switch
    {
        SensorPresentationState.Live => _text["Battery_Live"],
        SensorPresentationState.Simulated => _text["Status_Simulated"],
        SensorPresentationState.Unsupported => _text["Status_Unsupported"],
        SensorPresentationState.Unavailable => _text["Status_Unavailable"],
        SensorPresentationState.Loading => _text["Status_Loading"],
        SensorPresentationState.NotRequested => _text["Status_NotRequested"],
        SensorPresentationState.Error => _text["Status_Error"],
        _ => _text["Status_Disconnected"]
    };
}
