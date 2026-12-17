using AudiAI.App.ViewModels;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using Xunit;

namespace AudiAI.Tests;

/// <summary>
/// The Livedata page must show one tile per catalogue PID, refresh them from real ECU answers
/// only, and never keep a stale value: when the session closes the tiles go back to "–" /
/// Frånkopplad. Unsupported PIDs show N/A / Stöds ej, timeouts show Fel.
/// </summary>
public sealed class LiveDataViewModelTests
{
    private static SensorDefinition Sensor(int pid, double scale = 1d, double offset = 0d,
        ObdPidDecode decode = ObdPidDecode.Linear, string unit = "u") => new()
        {
            Key = $"test.{pid:X2}",
            DisplayName = $"Test {pid:X2}",
            Unit = unit,
            Source = "test",
            ObdPid = pid,
            Scale = scale,
            Offset = offset,
            Decode = decode
        };

    private static readonly SensorDefinition Rpm = Sensor(0x0C, scale: 0.25d, unit: "rpm");
    private static readonly SensorDefinition FuelStatus = Sensor(0x03, decode: ObdPidDecode.LookupByte, unit: "läge");

    private static ObdIIRequest Mode01(byte pid) => new(ObdIIMode.ShowCurrentData, pid);

    private static ObdIIResponse BitmapBlock(byte blockPid, params byte[] pids) =>
        new(0x41, blockPid, BuildBitmapForBlock(blockPid, pids));

    private static byte[] BuildBitmapForBlock(byte blockPid, byte[] pids)
    {
        var bitmap = new byte[4];
        foreach (var pid in pids)
        {
            var blockBase = ObdPidSupport.BlockPidFor(pid);
            if (blockBase != blockPid) continue; // PID not in this block
            var index = pid - blockBase - 1;
            bitmap[index / 8] |= (byte)(0x80 >> (index % 8));
        }
        return bitmap;
    }

    private static (LiveDataViewModel vm, FakeObdClient client) CreateVm(
        IReadOnlyList<SensorDefinition> sensors, bool open = true)
    {
        var client = new FakeObdClient { IsOpen = open };
        // Advertise PID 0x00 support for all tested PIDs in block 0x00 (0x01-0x20)
        var allPids = sensors.Where(s => s.ObdPid is >= 0x01 and <= 0x20).Select(s => (byte)s.ObdPid!.Value).ToArray();
        if (allPids.Length > 0)
        {
            client.Responses[Mode01(0x00)] = BitmapBlock(0x00, allPids);
        }
        var vm = new LiveDataViewModel(new LiveDataService(client), sensors);
        return (vm, client);
    }

    [Fact]
    public async Task Refresh_LiveAnswers_TilesShowFormattedValues()
    {
        var (vm, client) = CreateVm([Rpm, FuelStatus]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]); // 714.75 rpm
        client.Responses[Mode01(0x03)] = new ObdIIResponse(0x41, 0x03, [0x02]); // closed loop

        await vm.RefreshAsync();

        var rpmTile = Assert.Single(vm.Tiles, t => t.Key == "test.0C");
        Assert.Equal(ReadingStatus.Live, rpmTile.Status);
        Assert.Equal("Live", rpmTile.StatusText);
        Assert.Equal("714,75", rpmTile.ValueText); // sv-SE decimal comma
        Assert.Equal("rpm", rpmTile.Unit);

        var fuelTile = Assert.Single(vm.Tiles, t => t.Key == "test.03");
        Assert.Equal(ReadingStatus.Live, fuelTile.Status);
        Assert.Equal("Sluten slinga", fuelTile.ValueText);
    }

    [Fact]
    public async Task Refresh_WhenSessionCloses_TilesClear_NoStaleValues()
    {
        var (vm, client) = CreateVm([Rpm]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);
        await vm.RefreshAsync();
        Assert.Equal("714,75", Assert.Single(vm.Tiles).ValueText);

        // Session dies; the service must not send anything and the tile must not keep 714,75.
        client.IsOpen = false;
        client.OpenKeepsClosed = true;
        await vm.RefreshAsync();

        var tile = Assert.Single(vm.Tiles);
        Assert.Equal(ReadingStatus.Disconnected, tile.Status);
        Assert.Equal("–", tile.ValueText);
        Assert.Equal("Frånkopplad", tile.StatusText);
    }

    [Fact]
    public async Task Refresh_NegativeAnswer_TileShowsUnsupported()
    {
        var (vm, client) = CreateVm([Rpm]);
        client.Failures[Mode01(0x0C)] = ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.");

        await vm.RefreshAsync();

        var tile = Assert.Single(vm.Tiles);
        Assert.Equal(ReadingStatus.Unsupported, tile.Status);
        Assert.Equal("N/A", tile.ValueText);
        Assert.Equal("Stöds ej", tile.StatusText);
    }

    [Fact]
    public async Task Refresh_Timeout_TileShowsError()
    {
        var (vm, client) = CreateVm([Rpm]);
        client.Failures[Mode01(0x0C)] = ObdIIResult.Failed("OBD-II-förfrågan misslyckades: timeout");

        await vm.RefreshAsync();

        var tile = Assert.Single(vm.Tiles);
        Assert.Equal(ReadingStatus.Error, tile.Status);
        Assert.Equal("–", tile.ValueText);
        Assert.Equal("Fel", tile.StatusText);
    }

    [Fact]
    public async Task Refresh_NoSession_TilesDisconnected_AndNothingSent()
    {
        var (vm, client) = CreateVm([Rpm], open: false);
        client.OpenKeepsClosed = true;

        await vm.RefreshAsync();

        var tile = Assert.Single(vm.Tiles);
        Assert.Equal(ReadingStatus.Disconnected, tile.Status);
        Assert.Equal("–", tile.ValueText);
        Assert.Equal(0, client.SendCalls);
    }

    [Fact]
    public async Task Refresh_AttachFailure_IsDisconnected_NotSensorError()
    {
        // No interface/bridge available: looking for a session throws. That must read as
        // "disconnected", not as though every sensor had failed.
        var client = new FakeObdClient { IsOpen = false, OpenThrows = true };
        var vm = new LiveDataViewModel(new LiveDataService(client), [Rpm]);

        await vm.RefreshAsync();

        var tile = Assert.Single(vm.Tiles);
        Assert.Equal(ReadingStatus.Disconnected, tile.Status);
        Assert.Equal("Frånkopplad", tile.StatusText);
        Assert.Equal("–", tile.ValueText);
        Assert.Contains("Frånkopplad", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal(0, client.SendCalls);
    }

    [Fact]
    public void Ctor_ExcludesSensorsWithoutPid_FromTiles()
    {
        var noPid = Sensor(0x00) with { ObdPid = null };
        var (vm, _) = CreateVm([Rpm, noPid]);

        Assert.Single(vm.Tiles);
        Assert.Equal("test.0C", vm.Tiles[0].Key);
    }

    [Fact]
    public async Task StartAndStopPolling_TogglesIsPolling()
    {
        var (vm, _) = CreateVm([Rpm]);

        await vm.StartPollingCommand.ExecuteAsync(null);
        Assert.True(vm.IsPolling);

        await vm.StopPollingCommand.ExecuteAsync(null);
        Assert.False(vm.IsPolling);
    }

    [Fact]
    public async Task Refresh_UpdatesStatusText_WithTimestampWhenLive()
    {
        var (vm, client) = CreateVm([Rpm]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);

        await vm.RefreshAsync();

        Assert.Contains("Senaste läsning", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task History_OnlyLiveValuesAreAppended()
    {
        var (vm, client) = CreateVm([Rpm]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);

        await vm.RefreshAsync();

        var tile = Assert.Single(vm.Tiles);
        var point = Assert.Single(tile.History);
        Assert.Equal(714.75d, point.Value, 3);
    }

    [Fact]
    public async Task History_NoAppendOnUnsupportedOrError()
    {
        var (vm, client) = CreateVm([Rpm]);
        var tile = Assert.Single(vm.Tiles);

        client.Failures[Mode01(0x0C)] = ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.");
        await vm.RefreshAsync();
        Assert.Empty(tile.History);

        client.Failures[Mode01(0x0C)] = ObdIIResult.Failed("OBD-II-förfrågan misslyckades: timeout");
        await vm.RefreshAsync();
        Assert.Empty(tile.History);
    }

    [Fact]
    public void History_IsCappedAt120()
    {
        var tile = new LiveSensorTile(Rpm);

        for (var i = 0; i < 150; i++)
        {
            tile.AppendHistory(DateTimeOffset.UtcNow, i);
        }

        Assert.Equal(LiveSensorTile.MaxHistoryPoints, tile.History.Count);
        Assert.Equal(30d, tile.History.Peek().Value);
    }

    [Fact]
    public async Task SelectingTile_RebuildsChartFromItsHistory()
    {
        var (vm, client) = CreateVm([Rpm, FuelStatus]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);
        client.Responses[Mode01(0x03)] = new ObdIIResponse(0x41, 0x03, [0x02]);
        await vm.RefreshAsync();

        var rpmTile = vm.Tiles.First(t => t.Key == "test.0C");
        vm.SelectedTile = rpmTile;

        var series = Assert.IsType<LineSeries<ObservablePoint>>(Assert.Single(vm.ChartSeries));
        Assert.NotNull(series.Values);
        Assert.Equal(rpmTile.History.Count, series.Values!.Count());
    }

    [Fact]
    public void FormatValue_LookupPids_MapToSwedishText()
    {
        Assert.Equal("Sluten slinga", LiveDataViewModel.FormatValue(FuelStatus, 0x02));
        Assert.Equal("Öppen slinga", LiveDataViewModel.FormatValue(FuelStatus, 0x01));
        Assert.Equal("Bensin", LiveDataViewModel.FormatValue(Sensor(0x51, decode: ObdPidDecode.LookupByte), 0x01));
        Assert.Equal("EOBD", LiveDataViewModel.FormatValue(Sensor(0x1C, decode: ObdPidDecode.LookupByte), 0x02));
        Assert.Equal("12,60", LiveDataViewModel.FormatValue(Sensor(0x42, scale: 0.001d, unit: "V"), 12.6));
    }

    private sealed class FakeObdClient : IOBDIIClient
    {
        public Dictionary<ObdIIRequest, ObdIIResponse> Responses { get; } = new();
        public Dictionary<ObdIIRequest, ObdIIResult> Failures { get; } = new();
        public bool IsOpen { get; set; }
        public bool OpenKeepsClosed { get; set; }
        public bool OpenThrows { get; set; }
        public int SendCalls { get; private set; }

        public Task OpenAsync(CancellationToken cancellationToken = default)
        {
            if (OpenThrows)
            {
                throw new InvalidOperationException("Ingen brygga tillgänglig.");
            }

            if (!OpenKeepsClosed)
            {
                IsOpen = true;
            }

            return Task.CompletedTask;
        }

        public Task CloseAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = false;
            return Task.CompletedTask;
        }

        public Task<ObdIIResult> SendRequestAsync(
            ObdIIRequest request, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            SendCalls++;
            if (Failures.TryGetValue(request, out var failure))
            {
                return Task.FromResult(failure);
            }

            return Responses.TryGetValue(request, out var response)
                ? Task.FromResult(ObdIIResult.Ok(response))
                : Task.FromResult(ObdIIResult.Failed("No simulated response."));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
