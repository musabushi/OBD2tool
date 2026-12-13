using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AudiAI.App;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.App.Views;
using Xunit;

namespace AudiAI.Tests;

/// <summary>Exercises the actual application resources and navigation on a WPF STA thread.</summary>
public sealed class ViewXamlTests
{
    [Fact]
    public void Arbetsytan_LaddarKoppladeVyerTemanOchLayout()
    {
        Exception? failure = null;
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
                    ["obdii"] = typeof(ObdIIView)
                };
                foreach (var page in main.Pages.Where(page => page.IsAvailable))
                {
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
                }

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
                Assert.Equal(Color.FromRgb(11, 15, 25), Assert.IsType<SolidColorBrush>(window.Background).Color);
                CaptureIfRequested(window, "diagcore-ui1-dark.png");

                main.ToggleThemeCommand.Execute(null);
                Layout(window, 1280, 800, 1);
                Assert.Equal(Color.FromRgb(242, 245, 251), Assert.IsType<SolidColorBrush>(window.Background).Color);
                CaptureIfRequested(window, "diagcore-ui1-light.png");
                foreach (var (key, expected) in restoredViews)
                {
                    main.NavigateToCommand.Execute(key);
                    Layout(window, 1280, 800, 1);
                    Assert.IsType(expected, FindVisual<UserControl>(pageContent));
                }

                main.NavigateToCommand.Execute("dashboard");
                main.ToggleThemeCommand.Execute(null);
                Layout(window, 1280, 800, 1);
                Assert.Equal(Color.FromRgb(11, 15, 25), Assert.IsType<SolidColorBrush>(window.Background).Color);
                window.Close();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(45)), "XAML-kontrollen tog för lång tid");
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

    private static T? FindVisual<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                return match;
            }

            if (FindVisual<T>(child) is { } descendant)
            {
                return descendant;
            }
        }

        return null;
    }

    private static void CaptureIfRequested(Window window, string name)
    {
        var directory = Environment.GetEnvironmentVariable("DIAGCORE_UI1_CAPTURE_DIR");
        if (string.IsNullOrEmpty(directory))
        {
            return;
        }

        var root = (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap(1280, 800, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoding = new PngBitmapEncoder();
        encoding.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(Path.Combine(directory, name));
        encoding.Save(output);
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
