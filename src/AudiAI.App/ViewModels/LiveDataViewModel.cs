using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;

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

    public LiveDataViewModel(LiveDataService service, IReadOnlyList<SensorDefinition>? sensors = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _sensors = (sensors ?? ObdSensorCatalogue.Create()).Where(s => s.ObdPid is not null).ToList();

        Tiles = new ObservableCollection<LiveSensorTile>(_sensors.Select(s => new LiveSensorTile(s)));

        ChartXAxes =
        [
            new Axis
            {
                Labeler = value => _chartOrigin is { } origin
                    ? origin.AddSeconds(value).ToLocalTime()
                        .ToString("HH:mm:ss", CultureInfo.GetCultureInfo("sv-SE"))
                    : string.Empty,
                MinStep = 1
            }
        ];

        SelectedTile = Tiles.FirstOrDefault();

        _timer = new DispatcherTimer { Interval = PollInterval };
        _timer.Tick += async (_, _) => await OnTimerTickAsync();
    }

    /// <summary>One tile per polled sensor.</summary>
    public ObservableCollection<LiveSensorTile> Tiles { get; }

    [ObservableProperty]
    private LiveSensorTile? selectedTile;

    /// <summary>The selected sensor's history as one line series; empty without live points.</summary>
    public ObservableCollection<ISeries> ChartSeries { get; } = [];

    /// <summary>Time axis: X is seconds since the first point, labelled as local wall-clock time.</summary>
    public Axis[] ChartXAxes { get; }

    [ObservableProperty]
    private bool isPolling;

    [ObservableProperty]
    private string statusText = "Frånkopplad – anslut via Gränssnitt.";

    public bool CanPoll => true;

    /// <summary>Called when the page is shown; performs one attach-only refresh.</summary>
    public async Task RefreshStateAsync() => await RefreshAsync();

    [RelayCommand]
    public async Task StartPollingAsync()
    {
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

    /// <summary>Stops the timer. Called when the user navigates away from the page.</summary>
    public void StopPolling()
    {
        IsPolling = false;
        _timer.Stop();
    }

    /// <summary>Reads all sensors once and repaints the tiles. Safe to call any time.</summary>
    public async Task RefreshAsync()
    {
        IReadOnlyList<LiveSensorReading> readings;
        try
        {
            readings = await _service.ReadSensorsAsync(_sensors, ReadTimeout);
        }
        catch (Exception ex)
        {
            readings = _sensors.Select(s => LiveSensorReading.FromSensor(
                s, ReadingStatus.Error, null, ex.Message)).ToList();
        }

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
                ReadingStatus.Live when reading.Value is { } value => FormatValue(tile.Sensor, value),
                ReadingStatus.Unsupported => "N/A",
                _ => "–"
            };

            // History is honest: only a fresh live value becomes a chart point.
            if (reading.Status == ReadingStatus.Live && reading.Value is { } numeric)
            {
                tile.AppendHistory(reading.ReadAtUtc, numeric);
                if (ReferenceEquals(tile, SelectedTile))
                {
                    selectedUpdated = true;
                }
            }

            tile.Apply(reading, valueText);
        }

        if (selectedUpdated)
        {
            RebuildChart();
        }

        StatusText = readings.Count > 0 && readings.All(r => r.Status == ReadingStatus.Disconnected)
            ? "Frånkopplad – anslut via Gränssnitt."
            : $"Senaste läsning {DateTime.Now:HH:mm:ss}";
    }

    partial void OnSelectedTileChanged(LiveSensorTile? value) => RebuildChart();

    /// <summary>Rebuilds the chart series from the selected tile's live history only.</summary>
    private void RebuildChart()
    {
        ChartSeries.Clear();

        var tile = SelectedTile;
        if (tile is null || tile.History.Count == 0)
        {
            _chartOrigin = null;
            return;
        }

        var origin = tile.History.Peek().Utc;
        _chartOrigin = origin;

        var points = tile.History
            .Select(point => new ObservablePoint((point.Utc - origin).TotalSeconds, point.Value))
            .ToList();

        ChartSeries.Add(new LineSeries<ObservablePoint>
        {
            Name = tile.DisplayName,
            Values = points,
            GeometrySize = 4,
            LineSmoothness = 0
        });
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
