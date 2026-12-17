using System.Globalization;
using System.Collections.Generic;
using AudiAI.App.Controls;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.Painting.Effects;
using Moq;
using Xunit;

namespace AudiAI.Tests;

public sealed class UI4D_E_Tests
{
    [Theory]
    [InlineData(typeof(RpmGauge), 0, 8000, 1000)]
    [InlineData(typeof(CoolantGauge), -40, 140, 20)]
    [InlineData(typeof(VoltageGauge), 10, 16, 1)]
    public void Gauge_NeutralDefaultsAndConfigurableRanges(Type type, double min, double max, double interval)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var gauge = Assert.IsAssignableFrom<GaugeBase>(Activator.CreateInstance(type));
                Assert.Equal(min, gauge.Minimum);
                Assert.Equal(max, gauge.Maximum);
                Assert.Equal(interval, gauge.MajorTickInterval);
                Assert.Null(gauge.WarningRangeStart);
                Assert.Null(gauge.CriticalRangeStart);
                gauge.Maximum = 125;
                gauge.MajorTickInterval = 5;
                gauge.MinorTickInterval = 1;
                gauge.WarningRangeStart = 90;
                gauge.WarningRangeEnd = 110;
                gauge.CriticalRangeStart = 110;
                gauge.CriticalRangeEnd = 125;
                Assert.Equal(125, gauge.Maximum);
                Assert.Equal(5, gauge.MajorTickInterval);
                Assert.Equal(1, gauge.MinorTickInterval);
                Assert.Equal(90d, gauge.WarningRangeStart);
                Assert.Equal(gauge.WarningRangeEnd, gauge.CriticalRangeStart);
                Assert.Equal(gauge.Maximum, gauge.CriticalRangeEnd);
            }
            catch (Exception ex)
            {
                error = ex;
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }

    // Existing catalogue and the pinned fake route in AutoScanServiceTests. No adapter is opened.
    internal static AutoScanResult Scan(Guid session, bool simulated, AutoScanEcuStatus status, int? count)
    {
        var route = new UdsReadRoute(0x7E0, 0x7E8, "fake", simulated);
        var row = new AutoScanEcuResult(0x7E0, "test", "", count ?? 0, status, "")
        {
            DtcReadSucceeded = count.HasValue
        };
        return new AutoScanResult([row], "", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch)
        {
            Source = new AutoScanSource(session, "ui-test", "Test", route)
        };
    }

    [Fact]
    public void Session_SimulatorWithoutUdsRouteNeverCountsAsMeasured()
    {
        var manager = new Mock<IDiagnosticSessionManager>();
        var session = new Mock<IDiagnosticSession>();
        session.SetupGet(s => s.IsOpen).Returns(true);
        session.SetupGet(s => s.IsSimulated).Returns(true);
        session.SetupGet(s => s.UdsReadRoute).Returns((UdsReadRoute?)null);
        manager.Setup(m => m.TryGetOpenSession("ui-test")).Returns(session.Object);
        var workspace = new DiagnosticWorkspace(VehicleProfileRegistry.CreateDefault(), manager.Object);
        workspace.UpdateSession("ui-test");
        Assert.True(workspace.HasSession);
        Assert.True(workspace.IsSimulated);
        workspace.UpdateSession(null);
        Assert.False(workspace.IsSimulated);
    }

    [Fact]
    public void Topology_RequiresApplicableProfileAndOmitsAmbiguousTargets()
    {
        var text = new LocalizationService();
        Assert.Empty(EcuTopologyNodeViewModel.Build(null, null, text));
        Assert.Empty(EcuTopologyNodeViewModel.Build(VwGolf1K_Apf.Create(), null, text));
        var catalogue = EcuTopologyNodeViewModel.Build(AudiA3_8P_Bgu.Create(), null, text);
        Assert.NotEmpty(catalogue);
        Assert.All(catalogue, node =>
        {
            Assert.Equal(EcuVerificationState.CatalogueExpected, node.VerificationState);
            Assert.Equal("TextMutedBrush", node.VerificationStateBrushKey);
            Assert.Null(node.CanResponseId);
            Assert.Null(node.FaultCount);
            Assert.Single(UdsCatalogue.Ecus, ecu => ecu.CanId == node.CanRequestId);
        });
        Assert.DoesNotContain(catalogue, node => node.CanRequestId is 0x7DF or 0x7E3);
    }

    [Theory]
    [InlineData(false, AutoScanEcuStatus.NoResponse, null, EcuVerificationState.CatalogueExpected, "TextMutedBrush")]
    [InlineData(false, AutoScanEcuStatus.Responded, null, EcuVerificationState.Discovered, "SecondaryBrush")]
    [InlineData(false, AutoScanEcuStatus.Ok, 0, EcuVerificationState.Verified, "SuccessBrush")]
    [InlineData(false, AutoScanEcuStatus.Fault, 2, EcuVerificationState.Verified, "SuccessBrush")]
    [InlineData(true, AutoScanEcuStatus.Ok, 0, EcuVerificationState.Simulated, "SecondaryBrush")]
    [InlineData(true, AutoScanEcuStatus.Responded, null, EcuVerificationState.Simulated, "SecondaryBrush")]
    public void Topology_SeparatesAddressesAndEvidence(bool simulated, AutoScanEcuStatus status, int? count,
        EcuVerificationState expected, string brush)
    {
        var nodes = EcuTopologyNodeViewModel.Build(AudiA3_8P_Bgu.Create(),
            Scan(Guid.NewGuid(), simulated, status, count), new LocalizationService());
        var engine = Assert.Single(nodes, node => node.LogicalAddress == 1);
        Assert.Equal("0x01", engine.LogicalAddressHex);
        Assert.Equal("0x7E0", engine.CanRequestIdHex);
        Assert.Equal(status == AutoScanEcuStatus.NoResponse ? "—" : "0x7E8", engine.CanResponseIdHex);
        Assert.Equal(expected, engine.VerificationState);
        Assert.Equal(brush, engine.VerificationStateBrushKey);
        Assert.Equal(count, engine.FaultCount);
        Assert.Equal(count.HasValue, engine.HasFaultCount);
        Assert.Equal(count?.ToString(CultureInfo.CurrentCulture) ?? "", engine.FaultCountDisplay);
        Assert.All(nodes.Where(n => n != engine), node => Assert.Equal(EcuVerificationState.CatalogueExpected, node.VerificationState));
    }

    [Fact]
    public void Topology_DoesNotPromoteUnattributedOrMismatchedResults()
    {
        var scan = Scan(Guid.NewGuid(), false, AutoScanEcuStatus.Ok, 0);
        var source = scan.Source!;
        foreach (var invalid in new[] { scan with { Source = null },
            scan with { Source = source with { Route = source.Route with { RequestCanId = 0x7E1 } } } })
        {
            var nodes = EcuTopologyNodeViewModel.Build(AudiA3_8P_Bgu.Create(), invalid, new LocalizationService());
            Assert.All(nodes, node => Assert.Equal(EcuVerificationState.CatalogueExpected, node.VerificationState));
        }
    }

    [Theory]
    [InlineData(false, MeasurementProvenance.PhysicallyVerified)]
    [InlineData(true, MeasurementProvenance.Simulated)]
    public void NumericValue_IsIndependentOfDisplayCultureAndClearedOnUnavailable(bool simulated, MeasurementProvenance provenance)
    {
        var tile = new LiveSensorTile(ObdSensorCatalogue.Create().First());
        tile.Apply(LiveSensorReading.FromSensor(tile.Sensor, ReadingStatus.Live, 12.75, "test"), "12,75", simulated);
        Assert.Equal(12.75, tile.NumericValue);
        Assert.Equal(provenance, tile.Provenance);
        tile.Apply(LiveSensorReading.FromSensor(tile.Sensor, ReadingStatus.NoResponse, null, "test"), "—", simulated);
        Assert.False(tile.HasValue);
        Assert.Null(tile.NumericValue);
        Assert.Equal(MeasurementProvenance.UnknownProvenance, tile.Provenance);
    }

    [Fact]
    public void Telemetry_WrapsAndRetainsLast120InTimeOrder()
    {
        var series = new TelemetrySeriesViewModel("test", "test", "u");
        for (var i = 0; i < 301; i++)
            series.AddPoint(new(DateTimeOffset.UnixEpoch.AddSeconds(i), i, MeasurementProvenance.Simulated, Guid.Empty));
        Assert.Equal(120, series.Points.Count);
        Assert.Equal(Enumerable.Range(181, 120).Select(i => (double)i), series.Points.ToList().Select(p => p!.Value));
    }

    [Fact]
    public void Telemetry_RejectsLatePointWithoutChangingNewSessionProvenance()
    {
        var series = new TelemetrySeriesViewModel("test", "test", "u");
        var old = Guid.NewGuid();
        series.Clear(old);
        var late = new TelemetryPoint(DateTimeOffset.UnixEpoch, 4, MeasurementProvenance.Simulated, old);
        series.AddPoint(late);
        series.Clear(Guid.NewGuid());
        series.AddPoint(late);
        Assert.Equal(0, series.Points.Count);
        Assert.Equal(MeasurementProvenance.UnknownProvenance, series.CurrentProvenance);
    }

    [Theory]
    [InlineData(MeasurementProvenance.PhysicallyVerified, MeasurementProvenance.Simulated)]
    [InlineData(MeasurementProvenance.Simulated, MeasurementProvenance.PhysicallyVerified)]
    [InlineData(MeasurementProvenance.UnknownProvenance, MeasurementProvenance.Simulated)]
    public void Telemetry_RejectsMixedProvenanceWithinSameSession(MeasurementProvenance first, MeasurementProvenance second)
    {
        var series = new TelemetrySeriesViewModel("test", "test", "u");
        var session = Guid.NewGuid();
        series.Clear(session);
        series.AddPoint(new TelemetryPoint(DateTimeOffset.UnixEpoch, 1, first, session));
        series.AddPoint(new TelemetryPoint(DateTimeOffset.UnixEpoch.AddSeconds(1), 2, second, session));
        Assert.Single(series.Points.ToList());
        Assert.Equal(first, series.CurrentProvenance);
    }

    [Fact]
    public void Chart_RendersNullYAsGapInActualLiveChartsPipeline()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var line = new LineSeries<ObservablePoint>
                {
                    Values =
                    [
                        new ObservablePoint(0, 1),
                        new ObservablePoint(1, 2),
                        new ObservablePoint(2, null),
                        new ObservablePoint(3, 4),
                        new ObservablePoint(4, 5)
                    ],
                    LineSmoothness = 0,
                    EnableNullSplitting = true
                };
                var chart = new LiveChartsCore.SkiaSharpView.WPF.CartesianChart
                {
                    Width = 400,
                    Height = 300,
                    Series = [line],
                    XAxes = [new LiveChartsCore.SkiaSharpView.Axis { MinLimit = 0, MaxLimit = 4 }],
                    YAxes = [new LiveChartsCore.SkiaSharpView.Axis { MinLimit = 0, MaxLimit = 6 }]
                };
                var window = new System.Windows.Window
                {
                    Width = 400,
                    Height = 300,
                    ShowInTaskbar = false,
                    WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
                    Left = -2000,
                    Top = -2000,
                    Content = chart
                };
                try
                {
                    window.Show();
                    chart.Measure(new System.Windows.Size(400, 300));
                    chart.Arrange(new System.Windows.Rect(0, 0, 400, 300));
                    var frame = new System.Windows.Threading.DispatcherFrame();
                    var timer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background)
                    {
                        Interval = TimeSpan.FromMilliseconds(250)
                    };
                    timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
                    timer.Start();
                    System.Windows.Threading.Dispatcher.PushFrame(frame);

                    var points = ((LiveChartsCore.ISeries)line).Fetch(chart.CoreChart).ToList();
                    Assert.Equal(5, points.Count);
                    Assert.False(points[0].IsEmpty);
                    Assert.False(points[1].IsEmpty);
                    Assert.True(points[2].IsEmpty);
                    Assert.False(points[3].IsEmpty);
                    Assert.False(points[4].IsEmpty);
                }
                finally
                {
                    window.Close();
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }

    [Theory]
    [InlineData(3000, false)]
    [InlineData(3001, true)]
    public void GapThreshold_IsStrictAndReachesChart(int milliseconds, bool gap)
    {
        var rpm = ObdSensorCatalogue.Create().Single(s => s.Key == "engine.rpm");
        var (vm, _) = CreateLive([rpm]);
        var tile = Assert.Single(vm.Tiles);
        var series = new TelemetrySeriesViewModel(tile.Key, tile.DisplayName, tile.Unit);
        series.AddPoint(new(DateTimeOffset.UnixEpoch, 1, MeasurementProvenance.Simulated, Guid.Empty));
        series.AddPoint(new(DateTimeOffset.UnixEpoch.AddMilliseconds(milliseconds), 2, MeasurementProvenance.Simulated, Guid.Empty));
        vm.SeriesBySensor[tile.Key] = series;
        vm.SelectedTile = null;
        vm.SelectedTile = tile;
        Assert.Equal(gap ? 3 : 2, series.Points.Count);
        Assert.Equal(gap, series.Points[1] is null);
        var line = Assert.IsType<LineSeries<ObservablePoint>>(Assert.Single(vm.ChartSeries));
        Assert.Equal(gap, line.Values!.ElementAt(1).Y is null);
        Assert.IsType<DashEffect>(Assert.IsType<SolidColorPaint>(line.Stroke).PathEffect);
        Assert.Contains(vm.Text["LiveData_ProvenanceSimulated"], line.Name);
    }

    [Fact]
    public async Task Replacement_ClearsPausedTelemetryAndAcceptsFirstReadingOfNewSession()
    {
        var rpm = ObdSensorCatalogue.Create().Single(s => s.Key == "engine.rpm");
        var (vm, client) = CreateLive([rpm]);
        var first = Guid.NewGuid();
        client.SessionId = first;
        vm.OnSessionStarted(first, true);
        await vm.RefreshAsync();

        // Debug: check tile status
        var tile = Assert.Single(vm.Tiles);
        Assert.Equal(ReadingStatus.Live, tile.Status);
        Assert.NotNull(tile.NumericValue);

        var series = Assert.Single(vm.SeriesBySensor).Value;
        Assert.Equal(first, Assert.Single(series.Points.ToList())!.SessionId);
        Assert.Equal(MeasurementProvenance.Simulated, series.CurrentProvenance);
        vm.ToggleChartPauseCommand.Execute(null);
        var replacement = Guid.NewGuid();
        client.SessionId = replacement;
        vm.OnSessionStarted(replacement, false);
        Assert.False(vm.IsChartPaused);
        Assert.Empty(vm.ChartSeries);
        Assert.True(vm.ShowChartEmpty);
        Assert.Empty(vm.Tiles[0].History);
        Assert.False(vm.Tiles[0].HasValue);
        Assert.Null(vm.Tiles[0].NumericValue);
        Assert.Equal("–", vm.Tiles[0].ValueText);
        Assert.Equal(SensorPresentationState.Disconnected, vm.Tiles[0].PresentationState);
        Assert.Equal(MeasurementProvenance.UnknownProvenance, vm.Tiles[0].Provenance);
        Assert.Equal(0, vm.LiveCount);
        Assert.Equal(1, vm.NoValueCount);
        Assert.Equal(0, series.Points.Count);
        Assert.Equal(replacement, series.CurrentSessionId);
        await vm.RefreshAsync();
        Assert.Equal(replacement, Assert.Single(series.Points.ToList())!.SessionId);
        Assert.Equal(MeasurementProvenance.PhysicallyVerified, series.CurrentProvenance);
    }

    [Fact]
    public async Task InFlightRefresh_ReplacementRejectsOldReadingBeforeTileOrHistoryUpdate()
    {
        var rpm = ObdSensorCatalogue.Create().Single(s => s.Key == "engine.rpm");
        var pending = new TaskCompletionSource<ObdIIResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (vm, client) = CreateLive([rpm]);
        client.AsyncResponses[Mode01(0x0C)] = pending.Task;
        var session1 = Guid.NewGuid();
        client.SessionId = session1;
        vm.OnSessionStarted(session1, true);
        var read = vm.RefreshAsync();
        Assert.False(read.IsCompleted);
        // Two requests are in flight: bitmap block 0x00 (immediate) and PID 0x0C (pending)
        Assert.Equal(2, client.SendCalls);
        var session2 = Guid.NewGuid();
        client.SessionId = session2;
        vm.OnSessionStarted(session2, false);
        pending.SetResult(RpmResponse());
        await read;
        Assert.False(vm.Tiles[0].HasValue);
        Assert.Null(vm.Tiles[0].NumericValue);
        Assert.Equal("–", vm.Tiles[0].ValueText);
        Assert.Equal(SensorPresentationState.Disconnected, vm.Tiles[0].PresentationState);
        Assert.Equal(MeasurementProvenance.UnknownProvenance, vm.Tiles[0].Provenance);
        Assert.Equal(0, vm.LiveCount);
        Assert.Equal(1, vm.NoValueCount);
        Assert.Contains(vm.Tiles[0], vm.FilteredTiles);
        Assert.Empty(vm.Tiles[0].History);
        Assert.Empty(vm.SeriesBySensor);
        Assert.Empty(vm.ChartSeries);
        Assert.True(vm.ShowChartEmpty);
        foreach (var mode in Enum.GetValues<LiveDataPresentationMode>())
        {
            vm.PresentationMode = mode;
            Assert.False(vm.Tiles[0].HasValue);
            Assert.Equal("–", vm.Tiles[0].ValueText);
            Assert.Null(vm.Tiles[0].NumericValue);
            Assert.Empty(vm.ChartSeries);
        }
    }

    [Fact]
    public void InstrumentTiles_ResolveByCatalogueKey()
    {
        var vm = new LiveDataViewModel(new LiveDataService(Mock.Of<IOBDIIClient>()));
        Assert.Equal("engine.rpm", vm.RpmTile?.Key);
        Assert.Equal("engine.coolant.temperature", vm.CoolantTile?.Key);
        Assert.Equal("electrical.control.module.voltage", vm.VoltageTile?.Key);
    }

    [Fact]
    public async Task SwitchingEveryPresentationMode_KeepsSelectionAndDoesNotTriggerAnotherRead()
    {
        var rpm = ObdSensorCatalogue.Create().Single(s => s.Key == "engine.rpm");
        var (vm, client) = CreateLive([rpm]);
        await vm.StartPollingAsync();
        try
        {
            var selected = Assert.Single(vm.Tiles);
            var initialCalls = client.SendCalls;
            foreach (var mode in Enum.GetValues<LiveDataPresentationMode>())
            {
                vm.PresentationMode = mode;
                Assert.Same(selected, vm.SelectedTile);
                Assert.True(vm.IsPolling);
                Assert.Equal(initialCalls, client.SendCalls);
            }
        }
        finally
        {
            vm.StopPolling();
        }
    }

    [Fact]
    public void Search_FiltersByKeyAndRestoresCatalogue()
    {
        var vm = new LiveDataViewModel(new LiveDataService(Mock.Of<IOBDIIClient>()));
        vm.SensorSearchText = "ENGINE.RPM";
        Assert.Same(vm.RpmTile, Assert.Single(vm.FilteredTiles));
        vm.SensorSearchText = "";
        Assert.Equal(vm.SensorCount, vm.FilteredTiles.Count());
    }

    // Same RPM vector as LiveDataViewModelTests. These are in-memory clients only.
    private static ObdIIResponse BitmapBlock(byte blockPid, params byte[] pids)
    {
        var bitmap = new byte[4];
        foreach (var pid in pids)
        {
            var blockBase = ObdPidSupport.BlockPidFor(pid);
            if (blockBase != blockPid) continue;
            var index = pid - blockBase - 1;
            bitmap[index / 8] |= (byte)(0x80 >> (index % 8));
        }
        return new ObdIIResponse(0x41, blockPid, bitmap);
    }

    private sealed class FakeObdClient : IOBDIIClient, IObdSessionContext
    {
        public Dictionary<ObdIIRequest, ObdIIResponse> Responses { get; } = new();
        public Dictionary<ObdIIRequest, ObdIIResult> Failures { get; } = new();
        public Dictionary<ObdIIRequest, Task<ObdIIResult>> AsyncResponses { get; } = new();
        public bool IsOpen { get; set; }
        public Guid? SessionId { get; set; }
        public int SendCalls { get; private set; }

        public Task OpenAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = true;
            return Task.CompletedTask;
        }

        public Task CloseAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = false;
            SessionId = null;
            return Task.CompletedTask;
        }

        public Task<ObdIIResult> SendRequestAsync(
            ObdIIRequest request, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            SendCalls++;
            if (AsyncResponses.TryGetValue(request, out var asyncResponse))
            {
                return asyncResponse;
            }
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

    private static (LiveDataViewModel vm, FakeObdClient client) CreateLive(IReadOnlyList<SensorDefinition> sensors, bool open = true)
    {
        var client = new FakeObdClient { IsOpen = open };
        // Advertise PID 0x00 support for all tested PIDs in block 0x00 (0x01-0x20)
        var allPids = sensors.Where(s => s.ObdPid is >= 0x01 and <= 0x20).Select(s => (byte)s.ObdPid!.Value).ToArray();
        if (allPids.Length > 0)
        {
            client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] = BitmapBlock(0x00, allPids);
        }
        // Set up default live responses for all sensors (can be overridden by tests)
        foreach (var sensor in sensors.Where(s => s.ObdPid is not null))
        {
            var pid = (byte)sensor.ObdPid!.Value;
            client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, pid)] = new ObdIIResponse(0x41, pid, [0x0B, 0x2B]);
        }
        var vm = new LiveDataViewModel(new LiveDataService(client), sensors);
        return (vm, client);
    }

    private static ObdIIRequest Mode01(byte pid) => new(ObdIIMode.ShowCurrentData, pid);

    private static ObdIIResult RpmResponse() => ObdIIResult.Ok(new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]));

    private static void VerifyOneRead(FakeObdClient client) =>
        Assert.Equal(1, client.SendCalls);
}
