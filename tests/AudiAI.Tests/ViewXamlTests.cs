using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AudiAI.App;
using AudiAI.App.Controls;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.App.Views;
using AudiAI.Core.Models;
using AudiAI.Core.Abstractions;
using AudiAI.Communication.Sessions;
using Moq;
using Xunit;

namespace AudiAI.Tests;

/// <summary>Exercises the actual application resources and navigation on a WPF STA thread.</summary>
public sealed class ViewXamlTests
{
    [Fact]
    public void Arbetsytan_LaddarKoppladeVyerTemanOchLayout()
    {
        Exception? failure = null;
        var stage = "startup";
        var thread = new Thread(() =>
        {
            try
            {
                var application = new AudiAI.App.App();
                application.InitializeComponent();
                application.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                var manager = new Mock<IDiagnosticSessionManager>();
                var session = new Mock<IDiagnosticSession>();
                var id = Guid.NewGuid();
                session.SetupGet(x => x.Id).Returns(id);
                session.SetupGet(x => x.IsOpen).Returns(true);
                session.SetupGet(x => x.IsSimulated).Returns(true);
                var scan = UI4D_E_Tests.Scan(id, true, AutoScanEcuStatus.Fault, 2);
                session.SetupGet(x => x.UdsReadRoute).Returns(scan.Source!.Route);
                var interfaces = new InterfacesViewModel(new FakeDiscoveryService());
                var main = ViewModelTests.CreateMain(interfaces, manager.Object);
                var window = new MainWindow
                {
                    DataContext = main,
                    Opacity = 0,
                    ShowActivated = false,
                    ShowInTaskbar = false,
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize
                };
                window.Show();
                var pageContent = (ContentControl)window.FindName("PageContent");
                var menu = (ListBox)window.FindName("NavigationListBox");
                Layout(window, 1280, 800, 1);
                Assert.Equal(main.Pages.Count, menu.Items.Count);
                Assert.Equal(5, ((System.Windows.Data.CollectionView)menu.Items).Groups?.Count);

                var restoredViews = new Dictionary<string, Type>
                {
                    ["autoscan"] = typeof(AutoScanView),
                    ["readiness"] = typeof(ReadinessView),
                    ["freezeframe"] = typeof(FreezeFrameView),
                    ["ecuid"] = typeof(EcuIdentificationView),
                    ["obdii"] = typeof(ObdIIView),
                    ["vehicleselection"] = typeof(VehicleSelectionView)
                };
                var capturePages = new HashSet<string>
                {
                    "dashboard", "vehicle", "autoscan", "controlunits", "faultcodes", "livedata", "vehicleselection"
                };
                foreach (var page in main.Pages.Where(page => page.IsAvailable))
                {
                    stage = page.Key;
                    main.NavigateToCommand.Execute(page.Key);
                    Layout(window, 1280, 800, 1);
                    Assert.Same(page, main.SelectedPage);
                    Assert.Same(page.ViewModel, pageContent.Content);
                    var renderedView = FindVisual<UserControl>(pageContent);
                    Assert.NotNull(renderedView);
                    if (restoredViews.TryGetValue(page.Key, out var expected))
                    {
                        Assert.IsType(expected, renderedView);
                    }

                    if (capturePages.Contains(page.Key))
                    {
                        CheckLayoutAndCapture(window, $"diagcore-ui2-dark-{page.Key}.png");
                    }
                }

                stage = "layout and theme";
                var dialog = new UiErrorDialog(main.Text, "Log");
                Layout(dialog, 425, 250, 1);

                main.NavigateToCommand.Execute("dashboard");
                foreach (var (pixelsWide, pixelsHigh) in new[] { (1280, 800), (1920, 1080), (2560, 1440) })
                {
                    foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                    {
                        Layout(window, pixelsWide, pixelsHigh, scale);
                        var compact = pixelsWide / scale < 980;
                        Assert.Equal(compact, window.IsNarrow);
                        Assert.InRange(menu.ActualWidth, compact ? 38 : 185, compact ? 60 : 220);
                        Assert.True(pageContent.ActualWidth > 500);
                        Assert.True(pageContent.ActualHeight > 90);
                    }
                }

                Layout(window, 1280, 800, 1);
                main.ToggleSidebarCommand.Execute(null);
                Layout(window, 1280, 800, 1);
                Assert.InRange(menu.ActualWidth, 38, 60);
                main.ToggleSidebarCommand.Execute(null);
                Layout(window, 1280, 800, 1);
                Assert.Equal(Color.FromRgb(11, 16, 20), Assert.IsType<SolidColorBrush>(window.Background).Color);
                AssertDashboardGauges(pageContent);
                var initialDashboard = Assert.IsType<DashboardView>(FindVisual<UserControl>(pageContent));
                var emptyToggle = Assert.IsType<ToggleButton>(initialDashboard.FindName("TopologyToggle"));
                emptyToggle.IsChecked = true;
                Layout(window, 1280, 800, 1);
                var empty = Assert.IsType<EcuTopologyControl>(initialDashboard.FindName("Topology"));
                Assert.False(empty.HasNodes);
                Assert.True(Assert.IsType<TextBlock>(empty.FindName("EmptyMessage")).IsVisible);
                emptyToggle.IsChecked = false;
                CapturePair(window, "disconnected", true);
                CheckLayoutAndCapture(window, "diagcore-ui1-dark.png", verify: AssertDashboardFits);
                Layout(window, 1920, 1080, 1);
                CheckLayoutAndCapture(window, "diagcore-ui4-dark-dashboard-1920.png", 1920, 1080, AssertDashboardFits);
                Layout(window, 1280, 800, 1);

                main.ToggleThemeCommand.Execute(null);
                Layout(window, 1280, 800, 1);
                Assert.Equal(Color.FromRgb(244, 246, 248), Assert.IsType<SolidColorBrush>(window.Background).Color);
                CheckLayoutAndCapture(window, "diagcore-ui1-light.png", verify: AssertDashboardFits);
                Layout(window, 1920, 1080, 1);
                CheckLayoutAndCapture(window, "diagcore-ui4-light-dashboard-1920.png", 1920, 1080, AssertDashboardFits);
                Layout(window, 1280, 800, 1);
                foreach (var (key, expected) in restoredViews)
                {
                    main.NavigateToCommand.Execute(key);
                    Layout(window, 1280, 800, 1);
                    Assert.IsType(expected, FindVisual<UserControl>(pageContent));
                }

                foreach (var key in capturePages)
                {
                    main.NavigateToCommand.Execute(key);
                    Layout(window, 1280, 800, 1);
                    CheckLayoutAndCapture(window, $"diagcore-ui2-light-{key}.png");
                }

                main.NavigateToCommand.Execute("dashboard");
                Layout(window, 1280, 800, 1);
                Assert.Contains("Inget fordon valt", main.VehicleSummary, StringComparison.OrdinalIgnoreCase);
                var dashboard = Assert.IsType<DashboardView>(FindVisual<UserControl>(pageContent));
                Assert.True(Assert.IsType<StackPanel>(dashboard.FindName("NoVehiclePanel")).IsVisible);
                CheckLayoutAndCapture(window, "diagcore-ui3-startup-light.png");
                stage = "vehicle selection";
                main.OpenVehicleSelectionCommand.Execute("identify");
                Layout(window, 1280, 800, 1);
                var selector = Assert.IsType<VehicleSelectionView>(FindVisual<UserControl>(pageContent));
                var identify = Assert.IsType<Button>(selector.FindName("IdentifyVinButton"));
                Assert.NotNull(identify.Command);
                Assert.False(identify.IsEnabled);
                CheckLayoutAndCapture(window, "diagcore-ui3-identification-light.png");

                var catalogTab = Assert.IsType<RadioButton>(selector.FindName("CatalogTab"));
                catalogTab.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                Layout(window, 1280, 800, 1);
                var select = FindVisual<Button>(selector, button => button.IsVisible &&
                    AutomationProperties.GetAutomationId(button) == "SelectCatalogProfile");
                Assert.NotNull(select);
                Assert.True(select.Command.CanExecute(select.CommandParameter));
                var chosen = Assert.IsType<AudiAI.Core.Models.VehicleProfile>(select.CommandParameter);
                select.Command.Execute(chosen);
                Layout(window, 1280, 800, 1);
                Assert.Contains(chosen.Model, main.VehicleSummary, StringComparison.Ordinal);
                CheckLayoutAndCapture(window, "diagcore-ui3-manual-selected-light.png");

                main.NavigateToCommand.Execute("dashboard");
                main.ToggleThemeCommand.Execute(null);
                Layout(window, 1280, 800, 1);
                Assert.Equal(Color.FromRgb(11, 16, 20), Assert.IsType<SolidColorBrush>(window.Background).Color);
                CheckLayoutAndCapture(window, "diagcore-ui4-selected-dashboard.png", verify: AssertDashboardFits);
                CapturePair(window, "dashboard", true);
                var selectedDashboard = Assert.IsType<DashboardView>(FindVisual<UserControl>(pageContent));
                var toggle = Assert.IsType<ToggleButton>(selectedDashboard.FindName("TopologyToggle"));
                toggle.IsChecked = true;
                Layout(window, 1280, 800, 1);
                var topology = Assert.IsType<EcuTopologyControl>(selectedDashboard.FindName("Topology"));
                Assert.True(topology.IsVisible);
                Assert.True(topology.HasNodes);
                Assert.All(topology.Nodes, node => Assert.Equal(EcuVerificationState.CatalogueExpected, node.VerificationState));
                Assert.NotNull(topology.SelectedNode);
                Assert.Null(topology.SelectedNode.CanResponseId);
                CapturePair(window, "catalogue-topology", true);

                var adapter = new InterfaceRowViewModel(new DiagnosticInterfaceDescriptor
                {
                    Id = "ui-test", DisplayName = "Simulator", Technology = "Simulator",
                    Availability = InterfaceAvailability.DriverReady
                });
                interfaces.Interfaces.Add(adapter);
                adapter.IsConnected = true;
                Assert.Equal(SessionConnectionState.AdapterConnected, main.CurrentConnectionState);
                adapter.IsConnected = false;
                manager.Setup(m => m.TryGetOpenSession("ui-test")).Returns(session.Object);
                manager.Setup(m => m.TryGetSessionIsOpen("ui-test", It.IsAny<CancellationToken>())).ReturnsAsync(true);
                adapter.IsConnected = true;
                Assert.Equal(SessionConnectionState.SessionOpen, main.CurrentConnectionState);
                Assert.True(main.IsSimulatedSession);
                Assert.Equal(main.Text["VehicleSelection_SimulatorSession"], main.SessionStatus);
                main.Dashboard.ApplyScan(scan);
                Assert.All(main.Dashboard.Steps, step => Assert.Equal(DashboardStepState.Simulated, step.State));
                Layout(window, 1280, 800, 1);
                Assert.Equal(EcuVerificationState.Simulated, topology.SelectedNode?.VerificationState);
                Assert.Equal(2, topology.SelectedNode?.FaultCount);
                var list = Assert.IsType<ListBox>(topology.FindName("NodeList"));
                list.SelectedIndex = 1;
                Assert.Same(topology.Nodes[1], topology.SelectedNode);
                list.SelectedIndex = 0;
                CapturePair(window, "expanded-topology", true);
                toggle.IsChecked = false;
                Layout(window, 1280, 800, 1);
                AssertDashboardGauges(pageContent);

                // === Explicitly simulated presentation (test double, never hardware) ===
                // Verifies that generated values are labelled Simulated and never look measured.
                stage = "simulated presentation";
                main.NavigateToCommand.Execute("livedata");
                Layout(window, 1280, 800, 1);
                var live = Assert.IsType<LiveDataViewModel>(main.Pages.First(page => page.Key == "livedata").ViewModel);
                Assert.True(live.IsSimulatedSession);
                Assert.Equal(live.Text["Status_Simulated"], live.ReadingLabel);
                Assert.Equal(main.Dashboard.Text["Status_Unavailable"], main.Dashboard.BatteryStatusText);
                var now = DateTimeOffset.UtcNow;
                foreach (var (tile, index) in live.Tiles.Select((tile, index) => (tile, index)))
                {
                    var value = tile.Key switch
                    {
                        "engine.rpm" => 1750d,
                        "engine.coolant.temperature" => 82d,
                        "electrical.control.module.voltage" => 13.75d,
                        _ => 10d + index
                    };
                    tile.Apply(
                        LiveSensorReading.FromSensor(tile.Sensor, ReadingStatus.Live, value, "test double"),
                        LiveDataViewModel.FormatValue(tile.Sensor, value),
                        simulated: true);
                    tile.AppendHistory(now, value);
                }

                var coolant = Assert.Single(live.Tiles, tile => tile.Key == "engine.coolant.temperature");
                var series = new TelemetrySeriesViewModel(coolant.Key, coolant.DisplayName, coolant.Unit);
                series.Clear(id);
                live.SeriesBySensor[coolant.Key] = series;
                for (var index = 0; index <= 10; index++)
                {
                    series.AddPoint(new TelemetryPoint(now.AddSeconds((index - 10) * 2), 72 + index,
                        MeasurementProvenance.Simulated, series.CurrentSessionId));
                }
                live.SelectedTile = coolant;
                live.IsPolling = true;
                live.StatusText = live.Text.GetString("LiveData_Updated", now.ToLocalTime().ToString("HH:mm:ss", live.Text.CurrentCulture));
                live.NotifyPresentationChanged();
                Layout(window, 1280, 800, 1);
                Assert.All(live.Tiles, tile => Assert.Equal(SensorPresentationState.Simulated, tile.PresentationState));
                CheckLayoutAndCapture(window, "diagcore-ui4-simulated-livedata.png");
                Layout(window, 1920, 1080, 1);
                CheckLayoutAndCapture(window, "diagcore-ui4-simulated-livedata-1920.png", 1920, 1080);
                Layout(window, 1280, 800, 1);

                var view = Assert.IsType<LiveDataView>(FindVisual<UserControl>(pageContent));
                var modes = Assert.IsType<ComboBox>(view.FindName("PresentationModeSelector"));
                Assert.Equal(LiveDataPresentationMode.Cards, modes.SelectedValue);
                Assert.Equal(live.Text["LiveData_PresentationMode"], modes.ToolTip);
                foreach (var mode in Enum.GetValues<LiveDataPresentationMode>())
                {
                    stage = $"livedata {mode}";
                    modes.SetCurrentValue(Selector.SelectedValueProperty, mode);
                    Layout(window, 1280, 800, 1);
                    Assert.Equal(mode, live.PresentationMode);
                    Assert.Same(coolant, live.SelectedTile);
                    Assert.True(live.IsPolling);
                    foreach (var candidate in Enum.GetValues<LiveDataPresentationMode>())
                    {
                        var panel = Assert.IsType<Border>(view.FindName($"{candidate}ModeContent"));
                        Assert.Equal(candidate == mode, panel.IsVisible);
                    }

                    if (mode == LiveDataPresentationMode.Table)
                    {
                        var table = Assert.IsType<ListView>(FindVisual<ListView>(view));
                        var columns = Assert.IsType<GridView>(table.View).Columns;
                        Assert.Equal(live.Text["LiveData_ColSensor"], Assert.IsType<TextBlock>(columns[0].Header).Text);
                    }
                    if (mode == LiveDataPresentationMode.Instruments)
                    {
                        AssertGauge<RpmGauge>(view, 1750);
                        AssertGauge<CoolantGauge>(view, 82);
                        AssertGauge<VoltageGauge>(view, 13.75);
                    }
                    if (mode == LiveDataPresentationMode.Graph)
                    {
                        Assert.False(live.ShowChartEmpty);
                        Assert.Single(live.ChartSeries);
                    }
                    CapturePair(window, $"live-{mode.ToString().ToLowerInvariant()}", false);
                }

                main.NavigateToCommand.Execute("dashboard");
                Layout(window, 1280, 800, 1);
                AssertGauge<RpmGauge>(pageContent, 1750);
                AssertGauge<CoolantGauge>(pageContent, 82);
                AssertGauge<VoltageGauge>(pageContent, 13.75);
                CapturePair(window, "dashboard-simulated", true);
                adapter.IsConnected = false;
                Layout(window, 1280, 800, 1);
                Assert.Equal(SessionConnectionState.Disconnected, main.CurrentConnectionState);
                AssertDashboardGauges(pageContent);
                Assert.True(live.ShowChartEmpty);
                Assert.All(main.Dashboard.EcuTopologyNodes, node => Assert.Null(node.FaultCount));
                main.NavigateToCommand.Execute("livedata");
                live.PresentationMode = LiveDataPresentationMode.Instruments;
                Layout(window, 1280, 800, 1);
                view = Assert.IsType<LiveDataView>(FindVisual<UserControl>(pageContent));
                CapturePair(window, "instruments-disconnected", false);
                Layout(window, 1280, 800, 1);
                var cleared = Assert.IsType<VoltageGauge>(FindVisual<VoltageGauge>(view));
                Assert.False(cleared.IsAvailable);
                Assert.Null(cleared.Value);
                Assert.Equal(MeasurementProvenance.UnknownProvenance, cleared.Provenance);

                window.Close();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        }) { IsBackground = true };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(300)), $"XAML verification timed out at {stage}");
        Assert.Null(failure);
    }

    [Fact]
    public void HardwareTabellen_HarIngenFastRadhojd()
    {
        // DataGrid.RowHeight is a double. WPF throws at runtime if its value is "Auto".
        var xaml = File.ReadAllText(Path.Combine(
            RepositoryRoot(), "src", "AudiAI.App", "Views", "HardwareView.xaml"));

        Assert.DoesNotContain("RowHeight=\"Auto\"", xaml, StringComparison.Ordinal);
        Assert.Contains("MinRowHeight=", xaml, StringComparison.Ordinal);
    }

    private static void Layout(Window window, int width, int height, double scale)
    {
        var size = new Size(width / scale, height / scale);
        window.Width = size.Width;
        window.Height = size.Height;
        window.InvalidateMeasure();
        window.Measure(size);
        window.Arrange(new Rect(size));
        window.Dispatcher.Invoke(static () => { }, DispatcherPriority.Background);
        window.UpdateLayout();
    }

    private static T? FindVisual<T>(DependencyObject root, Predicate<T>? condition = null) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match && (condition?.Invoke(match) ?? true))
            {
                return match;
            }

            if (FindVisual(child, condition) is { } descendant)
            {
                return descendant;
            }
        }

        return null;
    }

    private static void CapturePair(Window window, string name, bool dashboard)
    {
        var main = Assert.IsType<MainViewModel>(window.DataContext);
        var track = (SolidColorBrush)window.FindResource("GaugeTrackBrush");
        foreach (var theme in new[] { "dark", "light" })
        {
            foreach (var (w, h) in new[] { (1280, 800), (1920, 1080) })
            {
                Layout(window, w, h, 1);
                if (name == "live-graph")
                {
                    var label = ((SolidColorBrush)window.FindResource("TextSecondaryBrush")).Color;
                    Assert.Equal(label.R, main.LiveData.LegendPaint.Color.Red);
                }
                CheckLayoutAndCapture(window, $"ui4de-{name}-{theme}-{w}x{h}.png", w, h, dashboard ? AssertDashboardFits : null);
                Assert.Equal(theme == "light", main.IsLightTheme);
                Assert.Equal(theme == "light", track.Color != ((SolidColorBrush)window.FindResource("GaugeTrackBrush")).Color);
            }
            main.ToggleThemeCommand.Execute(null);
        }
        Layout(window, 1280, 800, 1);
    }

    private static void AssertDashboardGauges(DependencyObject page)
    {
        foreach (var gauge in new GaugeBase?[] { FindVisual<RpmGauge>(page), FindVisual<CoolantGauge>(page), FindVisual<VoltageGauge>(page) })
        {
            Assert.NotNull(gauge);
            Assert.True(gauge.ActualHeight > 120);
            Assert.False(gauge.IsAvailable);
            Assert.Null(gauge.Value);
            Assert.Null(gauge.WarningRangeStart);
            Assert.Null(gauge.CriticalRangeStart);
            Assert.Equal(0.42, Assert.IsType<Canvas>(gauge.Template.FindName("PART_GaugeCanvas", gauge)).Opacity);
            Assert.Equal("—", Assert.IsType<TextBlock>(gauge.Template.FindName("PART_ValueText", gauge)).Text);
            foreach (var part in new[] { "PART_NeedlePath", "PART_ValueArcPath" })
                Assert.Equal(Visibility.Collapsed, Assert.IsType<System.Windows.Shapes.Path>(gauge.Template.FindName(part, gauge)).Visibility);
        }
    }

    private static void AssertGauge<T>(FrameworkElement root, double expected) where T : GaugeBase
    {
        var gauge = Assert.IsType<T>(FindVisual<T>(root));
        Assert.True(gauge.IsAvailable);
        Assert.True(gauge.ActualHeight > 120);
        Assert.Equal(expected, gauge.Value);
        Assert.Equal(MeasurementProvenance.Simulated, gauge.Provenance);
        Assert.NotNull(gauge.Template);
    }

    private static void AssertDashboardFits(FrameworkElement root)
    {
        var dashboard = FindVisual<DashboardView>(root);
        Assert.NotNull(dashboard);
        var scroll = Assert.IsType<ScrollViewer>(dashboard.FindName("DashboardScroll"));
        Assert.True(scroll.ViewportHeight > 0);
        Assert.True(scroll.ScrollableHeight == 0,
            $"Dashboard at {root.ActualWidth}×{root.ActualHeight}: extent {scroll.ExtentHeight}, viewport {scroll.ViewportHeight}");
        Assert.Equal(Visibility.Collapsed, scroll.ComputedVerticalScrollBarVisibility);
        var slot = Assert.IsType<Canvas>(dashboard.FindName("InstrumentSlot"));
        if (slot.IsVisible)
        {
            var gauges = Assert.IsType<Grid>(slot.Children[0]);
            Assert.InRange(Math.Abs(slot.ActualWidth - gauges.ActualWidth), 0, 1);
        }
    }

    private static void CheckLayoutAndCapture(Window window, string name, int width = 1280, int height = 800,
        Action<FrameworkElement>? verify = null)
    {
        var directory = Environment.GetEnvironmentVariable("DIAGCORE_UI1_CAPTURE_DIR");
        if (string.IsNullOrEmpty(directory) && verify is null)
        {
            return;
        }

        var root = (FrameworkElement)window.Content;

        // The test desktop may be smaller than the requested capture size, so the window
        // itself cannot always grow. Lay the shell content out at the requested size instead;
        // this exercises the real layout at 1920x1080 without depending on screen geometry.
        var forced = Math.Abs(root.ActualWidth - width) > 0.5 || Math.Abs(root.ActualHeight - height) > 0.5;
        if (forced)
        {
            root.Width = width;
            root.Height = height;
            root.InvalidateMeasure();
            root.InvalidateArrange();
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));

            // Flush size bindings at the requested size before the last arrange.
            window.Dispatcher.Invoke(static () => { }, DispatcherPriority.Background);
        }

        if (name.StartsWith("ui4de-live-graph-", StringComparison.Ordinal))
        {
            // LiveCharts uses a throttled Skia redraw after the size change.
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(350) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        if (forced)
        {
            // Clear any clip from the smaller desktop without changing the production view.
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            Assert.Equal(width, root.ActualWidth);
            Assert.Equal(height, root.ActualHeight);
        }

        verify?.Invoke(root);
        if (!string.IsNullOrEmpty(directory))
        {
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoding = new PngBitmapEncoder();
            encoding.Frames.Add(BitmapFrame.Create(bitmap));
            using var output = File.Create(Path.Combine(directory, name));
            encoding.Save(output);
        }

        if (forced)
        {
            root.ClearValue(FrameworkElement.WidthProperty);
            root.ClearValue(FrameworkElement.HeightProperty);
            window.UpdateLayout();
        }
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AudiAIDiagnostic.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory.FullName;
    }
}
