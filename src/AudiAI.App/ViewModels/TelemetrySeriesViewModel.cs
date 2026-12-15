using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>
/// A single telemetry data point with timestamp, value, provenance, and session identity.
/// </summary>
public sealed record TelemetryPoint(
    DateTimeOffset Timestamp,
    double Value,
    MeasurementProvenance Provenance,
    Guid SessionId);

/// <summary>
/// Fixed-capacity ring buffer for telemetry points. Null entries represent gaps (missing data).
/// </summary>
/// <typeparam name="T">Element type (TelemetryPoint or null for gaps).</typeparam>
public sealed class CircularBuffer<T>
{
    private readonly T?[] _buffer;
    private int _head;
    private int _count;

    public CircularBuffer(int capacity)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive.");
        _buffer = new T[capacity];
        _head = 0;
        _count = 0;
    }

    public int Capacity => _buffer.Length;

    public int Count => _count;

    public T? this[int index]
    {
        get
        {
            if (index < 0 || index >= _count)
                throw new ArgumentOutOfRangeException(nameof(index));
            int actualIndex = (_head + index) % _buffer.Length;
            return _buffer[actualIndex];
        }
    }

    /// <summary>
    /// Adds an item to the buffer. If full, the oldest item is overwritten.
    /// </summary>
    public void Add(T? item)
    {
        if (_count < _buffer.Length)
        {
            _buffer[(_head + _count) % _buffer.Length] = item;
            _count++;
        }
        else
        {
            _buffer[_head] = item;
            _head = (_head + 1) % _buffer.Length;
        }
    }

    /// <summary>
    /// Removes the oldest item (at index 0).
    /// </summary>
    public void RemoveAt(int index)
    {
        if (index != 0)
            throw new ArgumentException("Only the oldest item (index 0) can be removed.", nameof(index));
        if (_count == 0)
            throw new InvalidOperationException("Buffer is empty.");

        _buffer[_head] = default;
        _head = (_head + 1) % _buffer.Length;
        _count--;
    }

    /// <summary>
    /// Clears all items from the buffer.
    /// </summary>
    public void Clear()
    {
        if (_count > 0)
        {
            Array.Clear(_buffer, 0, _buffer.Length);
            _head = 0;
            _count = 0;
        }
    }

    /// <summary>
    /// Returns all items in chronological order (oldest first).
    /// </summary>
    public IEnumerable<T?> ToList()
    {
        for (int i = 0; i < _count; i++)
        {
            yield return this[i];
        }
    }

    /// <summary>
    /// Returns the last (most recent) item, or default if empty.
    /// </summary>
    public T? LastOrDefault()
    {
        if (_count == 0)
            return default;
        int lastIndex = (_head + _count - 1) % _buffer.Length;
        return _buffer[lastIndex];
    }
}

/// <summary>
/// Session-scoped telemetry series for a single sensor.
/// Maintains a bounded buffer of points with gap insertion and late-result rejection.
/// </summary>
public sealed partial class TelemetrySeriesViewModel : ObservableObject
{
    public const int MaxHistoryPoints = 120;
    private static readonly TimeSpan GapThreshold = TimeSpan.FromSeconds(3.0);

    public string SensorKey { get; }
    public string DisplayName { get; }
    public string Unit { get; }

    public CircularBuffer<TelemetryPoint?> Points { get; }

    [ObservableProperty]
    private MeasurementProvenance _currentProvenance = MeasurementProvenance.UnknownProvenance;

    [ObservableProperty]
    private Guid _currentSessionId = Guid.Empty;

    [ObservableProperty]
    private bool _isPaused;

    public TelemetrySeriesViewModel(string sensorKey, string displayName, string unit)
    {
        SensorKey = sensorKey ?? throw new ArgumentNullException(nameof(sensorKey));
        DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
        Unit = unit ?? throw new ArgumentNullException(nameof(unit));
        Points = new CircularBuffer<TelemetryPoint?>(MaxHistoryPoints);
    }

    /// <summary>
    /// Adds a telemetry point to the series.
    /// Rejects points from other sessions (late-result rejection).
    /// Inserts a gap (null) if the time delta from the last point exceeds <see cref="GapThreshold"/>.
    /// </summary>
    public void AddPoint(TelemetryPoint point)
    {
        if (point.SessionId != CurrentSessionId)
            return; // Late result rejection: ignore points from stale sessions

        if (IsPaused)
            return;

        // A series belongs to one measurement provenance: simulated and physically measured
        // values must never be mixed inside the same chart series.
        if (Points.Count > 0 && CurrentProvenance != point.Provenance)
            return;

        // Gap insertion
        if (Points.Count > 0)
        {
            var lastPoint = Points.LastOrDefault();
            if (lastPoint is TelemetryPoint last && (point.Timestamp - last.Timestamp) > GapThreshold)
            {
                Points.Add(null); // null = gap
            }
        }

        Points.Add(point);
        CurrentProvenance = point.Provenance;
    }

    /// <summary>
    /// Clears the buffer and associates the series with a new session.
    /// </summary>
    public void Clear(Guid newSessionId)
    {
        Points.Clear();
        IsPaused = false;
        CurrentSessionId = newSessionId;
        CurrentProvenance = MeasurementProvenance.UnknownProvenance;
    }
}
