using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;
using AudiAI.App.Services;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.Painting.Effects;
using SkiaSharp;

namespace AudiAI.App.ViewModels;

/// <summary>
/// The Livedata page: polls every Mode 01 PID in the sensor catalogue every 2 s while polling
/// is on and a session is open. All reads go through <see cref="LiveDataService"/>'s single
/// gate (never parallel), attach to an already-open session only, and never show a stale value:
/// when the session closes, tiles go back to "–" / Frånkopplad.
/// </summary>
public sealed partial class LiveDataViewModel : ObservableObject
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(2);

    private readonly LiveDataService _service;
    private readonly IReadOnlyList<SensorDefinition> _sensors;
    private readonly DispatcherTimer _timer;
    private int _refreshing;
    private DateTimeOffset? _chartOrigin;
    private bool _lastReadDisconnected;
    private bool _sessionStateKnown;
    private bool _sessionOpen;
    private bool _sessionSimulated;
    private Guid _currentSessionId = Guid.Empty;

    public LiveDataViewModel(
        LiveDataService service,
        IReadOnlyList<SensorDefinition>? sensors = null,
        LocalizationService? localization = null,
        bool allowPolling = true)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        CanPoll = allowPolling;
        _sensors = (sensors ?? ObdSensorCatalogue.Create()).Where(s => s.ObdPid is not null).ToList();
        Text = localization ?? new LocalizationService();

        Tiles = new ObservableCollection<LiveSensorTile>(_sensors.Select(s => new LiveSensorTile(s, Text)));

        // Lazy-initialized session-scoped telemetry series per sensor
        // Created on first access to avoid overhead for sensors that aren't viewed
        SeriesBySensor = new Dictionary<string, TelemetrySeriesViewModel>(StringComparer.Ordinal);

        ChartXAxes =
        [
            new Axis
            {
                Labeler = value => _chartOrigin is { } origin
                    ? origin.AddSeconds(value).ToLocalTime().ToString("HH:mm:ss", Text.CurrentCulture)
                    : string.Empty,
                MinStep = 1,
                LabelsPaint = new SolidColorPaint(),
                SeparatorsPaint = new SolidColorPaint()
            }
        ];

        ChartYAxes = [new Axis { Name = AxisName() }];

        SelectedTile = Tiles.FirstOrDefault();

        Text.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != "Item[]")
            {
                return;
            }

            foreach (var tile in Tiles)
            {
                tile.RefreshText();
            }

            StatusText = _lastReadAt is { } updated && !_lastReadDisconnected
                ? Text.GetString("LiveData_Updated", updated.ToString("HH:mm:ss", Text.CurrentCulture))
                : Text["FaultCodes_Disconnected"];
            OnPropertyChanged(nameof(ChartPauseLabel));
            OnPropertyChanged(nameof(ChartValueAxisLabel));
            OnPropertyChanged(nameof(IntervalText));
            OnPropertyChanged(nameof(LiveCount));
            OnPropertyChanged(nameof(UnsupportedCount));
            OnPropertyChanged(nameof(NoValueCount));
            OnPropertyChanged(nameof(ShowChartEmpty));
            UpdateAxisName();
        };

        _timer = new DispatcherTimer { Interval = PollInterval };
        _timer.Tick += async (_, _) => await OnTimerTickAsync();
        StatusText = Text["FaultCodes_Disconnected"];
    }

    /// <summary>Shared localization instance for this page.</summary>
    public LocalizationService Text { get; }

    private DateTimeOffset? _lastReadAt;

    /// <summary>One tile per polled sensor.</summary>
    public ObservableCollection<LiveSensorTile> Tiles { get; }

    /// <summary>Session-scoped bounded telemetry series per sensor key.</summary>
    public Dictionary<string, TelemetrySeriesViewModel> SeriesBySensor { get; }

    [ObservableProperty]
    private LiveSensorTile? selectedTile;

    [ObservableProperty]
    private LiveDataPresentationMode presentationMode = LiveDataPresentationMode.Cards;

    public SolidColorPaint LegendPaint { get; private set; } = new(new SKColor(148, 163, 184));

    public string ReadingLabel => IsSimulatedSession ? Text["Status_Simulated"] : Text["Status_Live"];

    public LiveSensorTile? RpmTile => Tiles.FirstOrDefault(t => string.Equals(t.Key, "engine.rpm", StringComparison.OrdinalIgnoreCase));

    public LiveSensorTile? CoolantTile => Tiles.FirstOrDefault(t => string.Equals(t.Key, "engine.coolant.temperature", StringComparison.OrdinalIgnoreCase));

    public LiveSensorTile? VoltageTile => Tiles.FirstOrDefault(t => string.Equals(t.Key, "electrical.control.module.voltage", StringComparison.OrdinalIgnoreCase));

    internal void ApplyChartTheme(SKColor label, SKColor grid, SKColor measured, SKColor simulated)
    {
        LegendPaint = new SolidColorPaint(label);
    }

    /// <summary>The selected sensor's history as provenance-styled line series; empty without live points.</summary>
    public ObservableCollection<ISeries> ChartSeries { get; } = [];

    /// <summary>Time axis: X is seconds since the first point, labelled as local wall-clock time.</summary>
    public Axis[] ChartXAxes { get; }

    /// <summary>Value axes: one per unit category (temperature, pressure, voltage, rpm, other).</summary>
    public Axis[] ChartYAxes { get; private set; }

    [ObservableProperty]
    private bool isPolling;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChartPauseLabel))]
    private bool isChartPaused;

    [ObservableProperty]
    private string statusText = string.Empty;

    /// <summary>Search text for filtering sensor tiles.</summary>
    [ObservableProperty]
    private string sensorSearchText = string.Empty;

    /// <summary>Filtered tiles for display (based on search text).</summary>
    public IEnumerable<LiveSensorTile> FilteredTiles =>
        string.IsNullOrWhiteSpace(SensorSearchText)
            ? Tiles
            : Tiles.Where(t => t.DisplayName.Contains(SensorSearchText, StringComparison.OrdinalIgnoreCase)
                            || t.Key.Contains(SensorSearchText, StringComparison.OrdinalIgnoreCase));

    public string ChartPauseLabel => IsChartPaused ? Text["LiveData_ResumeChart"] : Text["LiveData_PauseChart"];

    public string ChartValueAxisLabel => Text.GetString("LiveData_ChartValueAxis", SelectedTile?.Unit ?? string.Empty);

    public string IntervalText => Text.GetString("LiveData_Interval", PollInterval.TotalSeconds);

    public int LiveCount => Tiles.Count(tile => tile.Status == ReadingStatus.Live);

    public int UnsupportedCount => Tiles.Count(tile => tile.Status == ReadingStatus.Unsupported);

    public int NoValueCount => Tiles.Count(tile => tile.Status is ReadingStatus.Disconnected or ReadingStatus.Error);

    /// <summary>Number of polled sensors; the catalogue excludes sensors without a PID.</summary>
    public int SensorCount => Tiles.Count;

    /// <summary>True while the selected sensor has no live history to draw.</summary>
    public bool ShowChartEmpty => SelectedTile is not { } tile || !SeriesBySensor.TryGetValue(tile.Key, out var series) || series.Points.Count == 0;

    public bool CanPoll { get; }

    /// <summary>True when the current session is the built-in simulator.</summary>
    public bool IsSimulatedSession => _sessionStateKnown && _sessionSimulated;

    /// <summary>Called when the page is shown; performs one attach-only refresh.</summary>
    public async Task RefreshStateAsync() => await RefreshAsync();

    [RelayCommand]
    public async Task StartPollingAsync()
    {
        if (!CanPoll)
        {
            return;
        }
        IsPolling = true;
        _timer.Start();
        await RefreshAsync();
    }

    [RelayCommand]
    public Task StopPollingAsync()
    {
        StopPolling();
        return Task.CompletedTask;
    }

    [RelayCommand]
    public async Task ReadNowAsync() => await RefreshAsync();

    [RelayCommand]
    private void ToggleChartPause()
    {
        IsChartPaused = !IsChartPaused;
        if (SelectedTile is { } tile && SeriesBySensor.TryGetValue(tile.Key, out var series))
        {
            series.IsPaused = IsChartPaused;
        }
        if (!IsChartPaused)
        {
            RebuildChart();
        }
    }

    /// <summary>Stops the timer. Called when the user navigates away from the page.</summary>
    public void StopPolling()
    {
        IsPolling = false;
        _timer.Stop();
    }

    internal DiagnosticWorkspace? Workspace { private get; set; }

    /// <summary>
    /// Tells the page whether a session is open, so a disconnected page never reads and
    /// never paints communication errors. Presentation-only: no transport behaviour changes.
    /// </summary>
    internal void SetSessionState(bool open, bool simulated)
    {
        _sessionStateKnown = true;
        if (_sessionOpen == open && _sessionSimulated == simulated)
        {
            return;
        }

        _sessionOpen = open;
        _sessionSimulated = simulated;
        OnPropertyChanged(nameof(IsSimulatedSession));
    }

    /// <summary>
    /// Called when a new diagnostic session starts (vehicle/profile change).
    /// Clears all session-scoped buffers and associates them with the new session ID.
    /// </summary>
    internal void OnSessionStarted(Guid sessionId, bool simulated)
    {
        _currentSessionId = sessionId;
        _sessionSimulated = simulated;
        _sessionOpen = true;
        _sessionStateKnown = true;
        IsChartPaused = false;

        foreach (var series in SeriesBySensor.Values)
        {
            series.Clear(sessionId);
        }

        _chartOrigin = null;
        _lastReadAt = null;
        _lastReadDisconnected = true;

        foreach (var tile in Tiles)
        {
            tile.History.Clear();
            tile.Reset();
        }

        StatusText = Text["FaultCodes_Disconnected"];
        RebuildChart();
        NotifyPresentationChanged();
        OnPropertyChanged(nameof(IsSimulatedSession));
    }

    internal void NotifyPresentationChanged()
    {
        OnPropertyChanged(nameof(LiveCount));
        OnPropertyChanged(nameof(UnsupportedCount));
        OnPropertyChanged(nameof(NoValueCount));
        OnPropertyChanged(nameof(ShowChartEmpty));
        OnPropertyChanged(nameof(FilteredTiles));
    }

    internal void ResetWorkspace()
    {
        StopPolling();
        _chartOrigin = null;
        _lastReadAt = null;
        _lastReadDisconnected = true;
        _currentSessionId = Guid.Empty;

        foreach (var tile in Tiles)
        {
            tile.History.Clear();
            tile.Reset();
        }

        foreach (var series in SeriesBySensor.Values)
        {
            series.Clear(Guid.Empty);
        }

        StatusText = Text["FaultCodes_Disconnected"];
        RebuildChart();
        NotifyPresentationChanged();
    }

    /// <summary>Reads all sensors once and repaints the tiles. Safe to call any time.</summary>
    public async Task RefreshAsync()
    {
        if (!CanPoll)
        {
            return;
        }
        // The shell has told us the session is closed: do not read, do not paint errors.
        if (_sessionStateKnown && !_sessionOpen)
        {
            ResetWorkspace();
            return;
        }

        var work = Workspace?.Capture() ?? default;
        if (Workspace is not null && work.Session is null)
        {
            ResetWorkspace();
            return;
        }

        var sessionAtStart = _currentSessionId;

        foreach (var tile in Tiles)
        {
            tile.MarkLoading();
        }

        IReadOnlyList<LiveSensorReading> readings;
        try
        {
            readings = await _service.ReadSensorsAsync(_sensors, ReadTimeout, work.Token);
        }
        catch (Exception ex)
        {
            // Per-sensor failures come back as Error readings; an exception here means the
            // service could not attach to an open session, so the page is disconnected.
            readings = _sensors.Select(s => LiveSensorReading.FromSensor(
                s, ReadingStatus.Disconnected, null, ex.Message)).ToList();
        }

        if (!work.IsCurrent) return;
        // A new session may have started while the read was in flight: reject the stale result.
        if (sessionAtStart != _currentSessionId) return;
        var byKey = readings.ToDictionary(r => r.Key);
        var selectedUpdated = false;
        foreach (var tile in Tiles)
        {
            if (!byKey.TryGetValue(tile.Key, out var reading))
            {
                continue;
            }

            var valueText = reading.Status switch
            {
                ReadingStatus.Live when reading.Value is { } value => FormatDisplayValue(tile.Sensor, value),
                ReadingStatus.Unsupported => "N/A",
                _ => "–"
            };

            // History is honest: only a fresh live value becomes a chart point.
            if (reading.Status == ReadingStatus.Live && reading.Value is { } numeric)
            {
                tile.AppendHistory(reading.ReadAtUtc, numeric);

                // Also add to session-scoped telemetry series with provenance (create on demand)
                var provenance = _sessionSimulated
                    ? MeasurementProvenance.Simulated
                    : MeasurementProvenance.PhysicallyVerified;
                if (!SeriesBySensor.TryGetValue(tile.Key, out var series))
                {
                    series = new TelemetrySeriesViewModel(tile.Key, tile.DisplayName, tile.Unit);
                    series.Clear(_currentSessionId);
                    SeriesBySensor[tile.Key] = series;
                }
                series.AddPoint(new TelemetryPoint(reading.ReadAtUtc, numeric, provenance, _currentSessionId));

                if (ReferenceEquals(tile, SelectedTile))
                {
                    selectedUpdated = true;
                }
            }

            tile.Apply(reading, valueText, _sessionSimulated);
        }

        if (selectedUpdated)
        {
            RebuildChart();
        }

        var liveReadings = readings.Count(reading => reading.Status == ReadingStatus.Live);
        _lastReadAt = liveReadings > 0 ? DateTimeOffset.Now : null;
        _lastReadDisconnected = liveReadings == 0;
        StatusText = _lastReadDisconnected
            ? Text["FaultCodes_Disconnected"]
            : Text.GetString("LiveData_Updated", _lastReadAt!.Value.ToLocalTime().ToString("HH:mm:ss", Text.CurrentCulture));
        NotifyPresentationChanged();
    }

    partial void OnSelectedTileChanged(LiveSensorTile? value)
    {
        UpdateAxisName();
        OnPropertyChanged(nameof(ChartValueAxisLabel));
        OnPropertyChanged(nameof(ShowChartEmpty));
        OnPropertyChanged(nameof(FilteredTiles));
        RebuildChart();
    }

    partial void OnSensorSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(FilteredTiles));
    }

    private string AxisName() => Text.GetString("LiveData_ChartValueAxis", SelectedTile?.Unit ?? string.Empty);

    private void UpdateAxisName()
    {
        if (ChartYAxes.Length > 0)
        {
            ChartYAxes[0].Name = AxisName();
        }
    }

    /// <summary>
    /// Rebuilds the chart series from the selected tile's session-scoped telemetry series.
    /// Creates separate LineSeries per provenance (measured solid, simulated dashed).
    /// Builds multi-axis Y axes grouped by unit category.
    /// </summary>
    private void RebuildChart()
    {
        if (IsChartPaused)
        {
            return;
        }

        ChartSeries.Clear();

        var tile = SelectedTile;
        if (tile is null || !SeriesBySensor.TryGetValue(tile.Key, out var series) || series.Points.Count == 0)
        {
            _chartOrigin = null;
            BuildMultiAxisYAxes();
            return;
        }

        // Determine chart origin from first non-gap point
        var firstPoint = series.Points.ToList().FirstOrDefault(p => p is not null);
        if (firstPoint is null)
        {
            _chartOrigin = null;
            BuildMultiAxisYAxes();
            return;
        }

        var origin = firstPoint.Timestamp;
        _chartOrigin = origin;

        // Buffer entries in chronological order; null entries are missing-data gaps.
        var entries = series.Points.ToList().ToList();

        // Builds the values for one provenance, keeping gaps (null Y) so the line breaks honestly
        // and entries belonging to another provenance also break continuity.
        List<ObservablePoint> BuildValues(MeasurementProvenance provenance)
        {
            var values = new List<ObservablePoint>(entries.Count);
            double lastX = 0;
            foreach (var entry in entries)
            {
                if (entry is null || entry.Provenance != provenance)
                {
                    values.Add(new ObservablePoint(lastX, null));
                    continue;
                }

                var x = (entry.Timestamp - origin).TotalSeconds;
                lastX = x;
                values.Add(new ObservablePoint(x, entry.Value));
            }
            return values;
        }

        bool HasProvenance(MeasurementProvenance provenance) =>
            entries.Any(entry => entry is not null && entry.Provenance == provenance);

        // Measured (PhysicallyVerified) series: solid orange
        if (HasProvenance(MeasurementProvenance.PhysicallyVerified))
        {
            ChartSeries.Add(new LineSeries<ObservablePoint>
            {
                Name = $"{tile.DisplayName} ({Text["LiveData_ProvenanceMeasured"]})",
                Values = BuildValues(MeasurementProvenance.PhysicallyVerified),
                GeometrySize = 4,
                LineSmoothness = 0,
                EnableNullSplitting = true,
                Stroke = new SolidColorPaint(new SKColor(255, 121, 0)) { StrokeThickness = 2 },
                Fill = null,
                GeometryStroke = new SolidColorPaint(new SKColor(255, 121, 0)) { StrokeThickness = 2 },
                GeometryFill = new SolidColorPaint(new SKColor(255, 121, 0)),
                IsHoverable = true
            });
        }

        // Simulated series: dashed cyan
        if (HasProvenance(MeasurementProvenance.Simulated))
        {
            var dashPaint = new SolidColorPaint(new SKColor(0, 217, 245)) { StrokeThickness = 2, PathEffect = new DashEffect(new float[] { 6, 4 }, 0) };

            ChartSeries.Add(new LineSeries<ObservablePoint>
            {
                Name = $"{tile.DisplayName} ({Text["LiveData_ProvenanceSimulated"]})",
                Values = BuildValues(MeasurementProvenance.Simulated),
                GeometrySize = 4,
                LineSmoothness = 0,
                EnableNullSplitting = true,
                Stroke = dashPaint,
                Fill = null,
                GeometryStroke = new SolidColorPaint(new SKColor(0, 217, 245)) { StrokeThickness = 2 },
                GeometryFill = new SolidColorPaint(new SKColor(0, 217, 245)),
                IsHoverable = true
            });
        }

        // Unknown provenance series: muted
        if (HasProvenance(MeasurementProvenance.UnknownProvenance))
        {
            ChartSeries.Add(new LineSeries<ObservablePoint>
            {
                Name = $"{tile.DisplayName} ({Text["LiveData_ProvenanceUnknown"]})",
                Values = BuildValues(MeasurementProvenance.UnknownProvenance),
                GeometrySize = 4,
                LineSmoothness = 0,
                EnableNullSplitting = true,
                Stroke = new SolidColorPaint(SKColors.Gray) { StrokeThickness = 2 },
                Fill = null,
                GeometryStroke = new SolidColorPaint(SKColors.Gray) { StrokeThickness = 2 },
                GeometryFill = new SolidColorPaint(SKColors.Gray),
                IsHoverable = true
            });
        }

        BuildMultiAxisYAxes();
    }

    /// <summary>
    /// Builds Y axes grouped by unit category: temperature, pressure, voltage, rpm, other.
    /// Only the axis relevant to the selected sensor is visible/active.
    /// </summary>
    private void BuildMultiAxisYAxes()
    {
        var tile = SelectedTile;
        if (tile is null)
        {
            ChartYAxes = [new Axis { Name = AxisName() }];
            return;
        }

        var unitCategory = GetUnitCategory(tile.Unit);
        var axes = new List<Axis>();

        // Primary axis for the selected sensor's unit category
        axes.Add(new Axis
        {
            Name = AxisName(),
            UnitWidth = GetUnitWidth(unitCategory),
            LabelsPaint = new SolidColorPaint(),
            SeparatorsPaint = new SolidColorPaint(),
            Position = AxisPosition.Start
        });

        ChartYAxes = axes.ToArray();
    }

    private static UnitCategory GetUnitCategory(string unit)
    {
        return unit.ToLowerInvariant() switch
        {
            var u when u.Contains("°c") || u.Contains("°f") || u.Contains("temp") => UnitCategory.Temperature,
            var u when u.Contains("kpa") || u.Contains("bar") || u.Contains("psi") || u.Contains("pressure") => UnitCategory.Pressure,
            var u when u.Contains("v") && !u.Contains("rpm") => UnitCategory.Voltage,
            var u when u.Contains("rpm") || u.Contains("tr/min") => UnitCategory.Rpm,
            _ => UnitCategory.Other
        };
    }

    private static double GetUnitWidth(UnitCategory category) => category switch
    {
        UnitCategory.Temperature => 40,
        UnitCategory.Pressure => 50,
        UnitCategory.Voltage => 30,
        UnitCategory.Rpm => 1000,
        _ => 10
    };

    private enum UnitCategory
    {
        Temperature,
        Pressure,
        Voltage,
        Rpm,
        Other
    }

    private async Task OnTimerTickAsync()
    {
        // Skip the tick if the previous cycle is still running: never queue up requests.
        if (Interlocked.Exchange(ref _refreshing, 1) == 1)
        {
            return;
        }

        try
        {
            await RefreshAsync();
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
        }
    }

    /// <summary>Formats a decoded value for display. Lookup-byte PIDs become Swedish text.</summary>
    public static string FormatValue(SensorDefinition sensor, double value)
    {
        return sensor.ObdPid switch
        {
            0x03 => DescribeFuelSystemStatus((int)value),
            0x1C => DescribeObdStandard((int)value),
            0x51 => DescribeFuelType((int)value),
            _ => value.ToString("0.00", CultureInfo.GetCultureInfo("sv-SE"))
        };
    }

    /// <summary>Formats a value with the active UI culture. Lookup labels remain Swedish catalogue text.</summary>
    private string FormatDisplayValue(SensorDefinition sensor, double value)
    {
        return sensor.ObdPid switch
        {
            0x03 => DescribeFuelSystemStatus((int)value),
            0x1C => DescribeObdStandard((int)value),
            0x51 => DescribeFuelType((int)value),
            _ => value.ToString("0.00", Text.CurrentCulture)
        };
    }

    private static string DescribeFuelSystemStatus(int bits) => bits switch
    {
        0x10 => "Bränsleavstängning",
        0x02 => "Sluten slinga",
        0x01 => "Öppen slinga",
        0x04 or 0x08 => "Öppen slinga (villkor)",
        0 => "–",
        _ => $"Bitkod {bits}"
    };

    private static string DescribeObdStandard(int code) => code switch
    {
        1 => "OBD-II",
        2 => "EOBD",
        3 => "EOBD + OBD-II",
        4 => "OBD-I",
        5 => "Ej OBD",
        _ => $"Kod {code}"
    };

    private static string DescribeFuelType(int code) => code switch
    {
        1 => "Bensin",
        2 => "Metanol",
        3 => "Etanol",
        4 => "Diesel",
        5 => "LPG",
        6 => "CNG",
        7 => "Propan",
        8 => "Elektrisk",
        _ => $"Kod {code}"
    };
}