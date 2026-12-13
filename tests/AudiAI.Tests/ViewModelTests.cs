using System.IO;
using System.Linq;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Tests.ObdII;
using AudiAI.Vehicle;
using AudiAI.Vehicle.Vag;
using Moq;
using Xunit;

namespace AudiAI.Tests;

public sealed class ViewModelTests
{
    private static DiagnosticInterfaceDescriptor Descriptor(
        InterfaceAvailability availability = InterfaceAvailability.DriverReady) => new()
    {
        Id = "j2534:Test",
        DisplayName = "Test PassThru",
        Technology = "J2534",
        Vendor = "Test",
        LibraryPath = @"C:\drivers\test.dll",
        Bitness = TransportBitness.X86,
        Availability = availability,
        StatusReason = "Testorsak"
    };

    internal static MainViewModel CreateMain(InterfacesViewModel? interfaces = null)
    {
        interfaces ??= new InterfacesViewModel(new FakeDiscoveryService());
        var registry = VehicleProfileRegistry.CreateDefault();
        var fakeSessions = new FakeDiagnosticSessionManager();
        var fakeUds = new UdsService(fakeSessions);
        var autoScan = new AutoScanViewModel(
            new AutoScanService(fakeUds, new Mock<Microsoft.Extensions.Logging.ILogger<AutoScanService>>().Object),
            fakeSessions);
        var fakeClient = new StubObdIIClient();
        var readiness = new ReadinessViewModel(
            new ReadinessService(fakeClient, new Mock<Microsoft.Extensions.Logging.ILogger<ReadinessService>>().Object),
            fakeClient);
        var freezeFrame = new FreezeFrameViewModel(
            new FreezeFrameService(fakeClient, new Mock<Microsoft.Extensions.Logging.ILogger<FreezeFrameService>>().Object),
            fakeClient);
        var ecuIdentification = new EcuIdentificationViewModel(
            new EcuIdentificationService(new UdsService(fakeSessions), new Mock<Microsoft.Extensions.Logging.ILogger<EcuIdentificationService>>().Object),
            fakeUds);

        return new MainViewModel(
            registry,
            new DashboardViewModel(registry.SelectedProfile),
            interfaces,
            new VehicleViewModel(registry),
            new DiagnosticsViewModel(new UdsService(fakeSessions)),
            new AiMechanicViewModel(
                new FakeSnapshotService(),
                new FakeMechanicService(),
                registry.SelectedProfile),
            new HistoryViewModel(),
            new SettingsViewModel(new AppSettingsService()),
            new ObdIIViewModel(new LiveDataService(fakeClient)),
            new LiveDataViewModel(new LiveDataService(fakeClient)),
            new VagCatalogViewModel(
                registry.SelectedProfile,
                new VagLabelLibrary(Path.Combine(Path.GetTempPath(), "audiai-viewmodel-tests")),
                new AppSettingsService(),
                new VagCatalogExportService()),
            new ReportsViewModel(new FakeDbContextFactory(), new LocalizationService()),
            new ECUCodingViewModel(),
            new AdaptationsViewModel(),
            autoScan,
            readiness,
            freezeFrame,
            ecuIdentification,
            fakeSessions);
    }

    private sealed class StubObdIIClient : IOBDIIClient
    {
        public bool IsOpen => true;
        public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<ObdIIResult> SendRequestAsync(ObdIIRequest request, TimeSpan? timeout = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(ObdIIResult.Failed("not used"));
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task InterfacesViewModel_PopulatesRowsFromDiscovery()
    {
        var viewModel = new InterfacesViewModel(new FakeDiscoveryService(Descriptor()));

        await viewModel.RefreshAsync();

        var row = Assert.Single(viewModel.Interfaces);
        Assert.Equal("Test PassThru", row.DisplayName);
        Assert.True(row.IsReady);
        Assert.Contains("1 gränssnitt", viewModel.LastScanText, StringComparison.Ordinal);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public void MainViewModel_GroupsPagesAndKeepsPlannedFeaturesUnavailable()
    {
        var interfaces = new InterfacesViewModel(new FakeDiscoveryService());
        var viewModel = CreateMain(interfaces);

        Assert.Equal(22, viewModel.Pages.Count);
        Assert.Equal(5, viewModel.Pages.Select(page => page.Group).Distinct().Count());
        Assert.Contains(viewModel.Pages, page => page.Key == "controlunits");
        Assert.Contains(viewModel.Pages, page => page.Key == "autoscan");
        Assert.Contains(viewModel.Pages, page => page.Key == "livedata");
        Assert.Contains(viewModel.Pages, page => page.Key == "readiness");
        Assert.Contains(viewModel.Pages, page => page.Key == "freezeframe");
        Assert.Contains(viewModel.Pages, page => page.Key == "ecuid");
        Assert.Contains(viewModel.Pages, page => page.Key == "obdii");
        Assert.Contains(viewModel.Pages, page => page.Key == "hardware");
        Assert.Contains(viewModel.Pages, page => page.Key == "faultcodes");
        Assert.Contains(viewModel.Pages, page => page.Key == "aimechanic");
        Assert.Contains(viewModel.Pages, page => page.Key == "reports");
        Assert.Contains(viewModel.Pages, page => page.Key == "ecucoding");
        Assert.Contains(viewModel.Pages, page => page.Key == "adaptations");
        Assert.Equal("dashboard", viewModel.Pages[0].Key);
        Assert.Same(viewModel.Pages[0], viewModel.SelectedPage);
        var planned = viewModel.Pages.Where(page => !page.IsAvailable).Select(page => page.Key);
        Assert.Equal(
            ["measuring", "ecucoding", "adaptations", "basicsettings", "outputtests", "servicefunctions", "history", "protocol"],
            planned);
        viewModel.NavigateToCommand.Execute("ecucoding");
        Assert.Equal("dashboard", viewModel.SelectedPage?.Key);
        viewModel.NavigateToCommand.Execute("autoscan");
        Assert.Equal("autoscan", viewModel.SelectedPage?.Key);
    }

    [Fact]
    public void MainViewModel_LanguageUpdatesTitlesWithoutReplacingNavigation()
    {
        var viewModel = CreateMain();
        var selected = viewModel.SelectedPage;
        Assert.NotNull(selected);
        Assert.Equal("Översikt", selected.Title);
        viewModel.ToggleLanguageCommand.Execute(null);
        Assert.Same(selected, viewModel.SelectedPage);
        Assert.Equal("Dashboard", selected.Title);
        Assert.Equal("Overview", selected.Group.Title);
        Assert.Equal("Disconnected", viewModel.SessionStatus);
    }

    [Fact]
    public void DashboardScan_UsesPositiveEvidenceAndDoesNotTurnMissingReadsIntoZeroFaults()
    {
        var dashboard = new DashboardViewModel(AudiA3_8P_Bgu.Create());
        var now = DateTimeOffset.UtcNow;
        const string exampleVin = "TEST0000000000001";
        var firstScan = new AutoScanResult(
            [new(0x7E0, "Test ECU", exampleVin, 0, AutoScanEcuStatus.Ok, "DTC unavailable")],
            string.Empty, now, now);
        dashboard.ApplyScan(firstScan);
        Assert.Equal(1, dashboard.ScannedEcuCount);
        Assert.Equal(exampleVin, dashboard.ScannedVin);
        Assert.Null(dashboard.ObservedDtcCount);

        var secondScan = new AutoScanResult(
            [new(0x7E0, "Test ECU", exampleVin, 2, AutoScanEcuStatus.Fault, ""),
             new(0x7E1, "Missing ECU", "", 0, AutoScanEcuStatus.NoResponse, "")],
            string.Empty, now, now);
        dashboard.ApplyScan(secondScan);
        Assert.Equal(1, dashboard.ScannedEcuCount);
        Assert.Equal(2, dashboard.ObservedDtcCount);
        Assert.Null(dashboard.Profile.Vin);

        var conflictingScan = secondScan with
        {
            Results = [secondScan.Results[0], new(0x7E1, "Other VIN", "TEST0000000000002", 0, AutoScanEcuStatus.Ok, "")]
        };
        dashboard.ApplyScan(conflictingScan);
        Assert.Null(dashboard.ScannedVin);
        Assert.Null(dashboard.ScannedEcuCount);
        Assert.Null(dashboard.ObservedDtcCount);
    }

    [Fact]
    public async Task MainViewModel_NavigatingAwayFromLivedata_StopsPolling()
    {
        var interfaces = new InterfacesViewModel(new FakeDiscoveryService());
        var viewModel = CreateMain(interfaces);
        var liveData = viewModel.Pages.First(p => p.Key == "livedata").ViewModel as LiveDataViewModel;
        Assert.NotNull(liveData);
        await liveData!.StartPollingCommand.ExecuteAsync(null);
        Assert.True(liveData.IsPolling);

        viewModel.SelectedPage = viewModel.Pages.First(p => p.Key == "livedata");
        viewModel.SelectedPage = viewModel.Pages.First(p => p.Key == "dashboard");

        Assert.False(liveData.IsPolling);
    }

    [Fact]
    public async Task MainViewModel_InitializeAsyncUpdatesSummaries()
    {
        var interfaces = new InterfacesViewModel(new FakeDiscoveryService(Descriptor()));
        var viewModel = CreateMain(interfaces);

        await viewModel.InitializeAsync();

        Assert.Contains("1 av 1", viewModel.ConnectionSummary, StringComparison.Ordinal);
        Assert.Contains("BGU", viewModel.VehicleSummary, StringComparison.Ordinal);
    }

    [Fact]
    public void DashboardViewModel_CountsReadyInterfaces()
    {
        var dashboard = new DashboardViewModel(AudiA3_8P_Bgu.Create());

        dashboard.Apply(
        [
            new InterfaceRowViewModel(Descriptor()),
            new InterfaceRowViewModel(Descriptor(InterfaceAvailability.NotConnected))
        ]);

        Assert.Equal(2, dashboard.Interfaces.Count);
        Assert.Contains("1 av 2", dashboard.InterfaceSummary, StringComparison.Ordinal);
    }

    [Fact]
    public void DashboardViewModel_NeverClaimsAVerifiedConnection()
    {
        var dashboard = new DashboardViewModel(AudiA3_8P_Bgu.Create());

        dashboard.Apply([new InterfaceRowViewModel(Descriptor(InterfaceAvailability.DriverReady))]);

        Assert.DoesNotContain(dashboard.Interfaces, row => row.Availability == InterfaceAvailability.Connected);
    }

    [Fact]
    public void VehicleViewModel_ShowsSensorsAsUnverified()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var viewModel = new VehicleViewModel(registry);

        Assert.NotEmpty(viewModel.Sensors);
        Assert.All(viewModel.Sensors, row => Assert.Equal("Ej verifierat", row.SupportText));
        Assert.Equal("Inte läst från fordon", viewModel.VinText);
    }
}
