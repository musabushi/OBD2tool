using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AudiAI.App;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.App.Views;
using AudiAI.Core.Models;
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

                var main = ViewModelTests.CreateMain();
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

                // === Explicitly simulated presentation (test double, never hardware) ===
                // Verifies that generated values are labelled Simulated and never look measured.
                stage = "simulated presentation";
                main.NavigateToCommand.Execute("livedata");
                Layout(window, 1280, 800, 1);
                var live = Assert.IsType<LiveDataViewModel>(main.Pages.First(page => page.Key == "livedata").ViewModel);
                live.SetSessionState(open: true, simulated: true);
                var now = DateTimeOffset.UtcNow;
                foreach (var (tile, index) in live.Tiles.Select((tile, index) => (tile, index)))
                {
                    var value = 10d + index;
                    tile.Apply(
                        LiveSensorReading.FromSensor(tile.Sensor, ReadingStatus.Live, value, "test double"),
                        LiveDataViewModel.FormatValue(tile.Sensor, value),
                        simulated: true);
                    tile.AppendHistory(now, value);
                }

                live.SelectedTile = live.Tiles.First();
                live.IsPolling = true;
                live.StatusText = live.Text.GetString("LiveData_Updated", now.ToLocalTime().ToString("HH:mm:ss", live.Text.CurrentCulture));
                live.NotifyPresentationChanged();
                Layout(window, 1280, 800, 1);
                Assert.All(live.Tiles, tile => Assert.Equal(SensorPresentationState.Simulated, tile.PresentationState));
                CheckLayoutAndCapture(window, "diagcore-ui4-simulated-livedata.png");
                Layout(window, 1920, 1080, 1);
                CheckLayoutAndCapture(window, "diagcore-ui4-simulated-livedata-1920.png", 1920, 1080);
                Layout(window, 1280, 800, 1);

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

    private static void AssertDashboardFits(FrameworkElement root)
    {
        var dashboard = FindVisual<DashboardView>(root);
        Assert.NotNull(dashboard);
        var scroll = Assert.IsType<ScrollViewer>(dashboard.FindName("DashboardScroll"));
        Assert.True(scroll.ViewportHeight > 0);
        Assert.True(scroll.ScrollableHeight == 0,
            $"Dashboard at {root.ActualWidth}×{root.ActualHeight}: extent {scroll.ExtentHeight}, viewport {scroll.ViewportHeight}");
        Assert.Equal(Visibility.Collapsed, scroll.ComputedVerticalScrollBarVisibility);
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

            // Some dashboard sizes react to the content height (the instrument panel fills
            // the remaining workspace), so run a second pass before rendering. Do not call
            // UpdateLayout here: that would let the parent window re-apply its smaller,
            // screen-clamped size and crop the capture.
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
