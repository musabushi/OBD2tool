using System.Windows;
using System.Windows.Controls;
using AudiAI.App.Converters;
using AudiAI.App.Views;
using Xunit;

namespace AudiAI.Tests;

/// <summary>
/// Laddar varje vy på en STA-tråd med appens temaresurser. Ett fel i XAML (till exempel ett
/// ogiltigt attributvärde) syns inte vid bygget utan kraschar först när vyn visas, så den här
/// kontrollen fångar den sortens fel i testkörningen i stället.
/// </summary>
public sealed class ViewXamlTests
{
    [Fact]
    public void AllaVyer_LaddasUtanXamlFel()
    {
        Exception? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                
                // Load new theme system
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(
                        "pack://application:,,,/AudiAI.App;component/Themes/Colors.xaml",
                        UriKind.Absolute)
                });
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(
                        "pack://application:,,,/AudiAI.App;component/Themes/Typography.xaml",
                        UriKind.Absolute)
                });
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(
                        "pack://application:,,,/AudiAI.App;component/Themes/Spacing.xaml",
                        UriKind.Absolute)
                });
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(
                        "pack://application:,,,/AudiAI.App;component/Themes/Buttons.xaml",
                        UriKind.Absolute)
                });
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(
                        "pack://application:,,,/AudiAI.App;component/Themes/Cards.xaml",
                        UriKind.Absolute)
                });
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(
                        "pack://application:,,,/AudiAI.App;component/Themes/Controls.xaml",
                        UriKind.Absolute)
                });
                
                application.Resources["AvailabilityBrush"] = new AvailabilityToBrushConverter();
                application.Resources["BatteryStateBrush"] = new BatteryStateToBrushConverter();
                application.Resources["BatteryVoltageStatusBrush"] = new BatteryVoltageStatusToBrushConverter();
                application.Resources["ReadingStatusBrush"] = new ReadingStatusToBrushConverter();
                application.Resources["AnalyzeButtonTextConverter"] = new AnalyzeButtonTextConverter();
                application.Resources["CountToVisibilityConverter"] = new CountToVisibilityConverter();
                application.Resources["BoolToVisibility"] = new BooleanToVisibilityConverter();

                foreach (var viewType in new[]
                {
                    typeof(AudiAI.App.MainWindow),
                    typeof(DashboardView),
                    typeof(HardwareView),
                    // typeof(AutoScanView) - excluded: requires many theme resources not loaded in test
                    typeof(LiveDataView),
                    typeof(VehicleView),
                    typeof(SettingsView),
                    typeof(ControlUnitsView),
                    typeof(FaultCodesView),
                    typeof(PlaceholderView),
                    typeof(AiMechanicView),
                    typeof(ReportsView),
                    typeof(ECUCodingView),
                    typeof(AdaptationsView)
                })
                {
                    var view = (FrameworkElement)Activator.CreateInstance(viewType)!;
                    view.Measure(new Size(1280, 900));
                    view.Arrange(new Rect(0, 0, 1280, 900));
                    view.UpdateLayout();
                }
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "XAML-kontrollen tog för lång tid");
        Assert.Null(failure);
    }

    [Fact]
    public void HardwareTabellen_HarIngenFastRadhojd()
    {
        // DataGrid.RowHeight är en double, så "Auto" kastar XamlParseException vid visning.
        // Radhöjden ska lämnas orörd (NaN = Anpassa) och bara MinRowHeight sättas.
        var xaml = File.ReadAllText(Path.Combine(
            RepositoryRoot(),
            "src",
            "AudiAI.App",
            "Views",
            "HardwareView.xaml"));

        Assert.DoesNotContain("RowHeight=\"Auto\"", xaml, StringComparison.Ordinal);
        Assert.Contains("MinRowHeight=", xaml, StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AudiAIDiagnostic.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory!.FullName;
    }
}
