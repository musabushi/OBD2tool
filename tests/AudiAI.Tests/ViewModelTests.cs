using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.AI;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Sessions;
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

    internal static MainViewModel CreateMain(InterfacesViewModel? interfaces = null, IDiagnosticSessionManager? manager = null)
    {
        interfaces ??= new InterfacesViewModel(new FakeDiscoveryService());
        var registry = VehicleProfileRegistry.CreateDefault();
        var fakeSessions = manager ?? new FakeDiagnosticSessionManager();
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
            new DashboardViewModel(registry, null, new LocalizationService()),
            interfaces,
            new VehicleViewModel(registry, new LocalizationService()),
            new DiagnosticsViewModel(new UdsService(fakeSessions), ecus: null, localization: new LocalizationService()),
            new AiMechanicViewModel(
                new FakeSnapshotService(),
                new FakeMechanicService(),
                registry,
                new AiProviderSettings()),
            new HistoryViewModel(),
            new SettingsViewModel(new AppSettingsService()),
            new ObdIIViewModel(new LiveDataService(fakeClient)),
            new LiveDataViewModel(new LiveDataService(fakeClient), null, new LocalizationService()),
            new VagCatalogViewModel(
                registry,
                new VagLabelLibrary(Path.Combine(Path.GetTempPath(), "audiai-viewmodel-tests")),
                new AppSettingsService(),
                new VagCatalogExportService(),
                new LocalizationService()),
            new ReportsViewModel(new FakeDbContextFactory(), new LocalizationService()),
            new ECUCodingViewModel(),
            new AdaptationsViewModel(),
            autoScan,
            readiness,
            freezeFrame,
            ecuIdentification,
            new VehicleSelectionViewModel(
                registry,
                fakeSessions,
                new UdsService(fakeSessions),
                new StubObdIIClient(),
                new LocalizationService()),
            fakeSessions,
            workspace: manager is null ? null : new DiagnosticWorkspace(registry, manager));
    }

    private sealed class StubObdIIClient : IOBDIIClient
    {
        public bool IsOpen { get; set; } = true;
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

        Assert.Equal(23, viewModel.Pages.Count);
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
        Assert.Contains(viewModel.Pages, page => page.Key == "vehicleselection");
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
        var registry = VehicleProfileRegistry.CreateDefault();
        registry.SelectProfile("audi-a3-8p-2007-bgu");
        var dashboard = new DashboardViewModel(registry, null, new LocalizationService());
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
            [new AutoScanEcuResult(0x7E0, "Test ECU", exampleVin, 2, AutoScanEcuStatus.Fault, "") { DtcReadSucceeded = true },
             new(0x7E1, "Missing ECU", "", 0, AutoScanEcuStatus.NoResponse, "")],
            string.Empty, now, now);
        dashboard.ApplyScan(secondScan);
        Assert.Equal(1, dashboard.ScannedEcuCount);
        Assert.Equal(2, dashboard.ObservedDtcCount);
        Assert.Null(dashboard.Profile?.Vin);

        var cleanScan = secondScan with
        {
            Results = [new AutoScanEcuResult(0x7E0, "Test ECU", exampleVin, 0, AutoScanEcuStatus.Ok, "")
                { DtcReadSucceeded = true }]
        };
        dashboard.ApplyScan(cleanScan);
        Assert.Equal(0, dashboard.ObservedDtcCount);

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

        // The shell now gates reads on a known session state. Mark the test session open so
        // this test keeps exercising navigation, not the disconnected presentation rule.
        liveData!.SetSessionState(open: true, simulated: false);
        await liveData.StartPollingCommand.ExecuteAsync(null);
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
        // With no default profile, VehicleSummary should show localized "No vehicle selected"
        // Default culture is sv-SE, so check for Swedish
        Assert.Contains("Inget fordon valt", viewModel.VehicleSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DashboardViewModel_CountsReadyInterfaces()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        registry.SelectProfile("audi-a3-8p-2007-bgu");
        var dashboard = new DashboardViewModel(registry, null, new LocalizationService());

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
        var registry = VehicleProfileRegistry.CreateDefault();
        registry.SelectProfile("audi-a3-8p-2007-bgu");
        var dashboard = new DashboardViewModel(registry, null, new LocalizationService());

        dashboard.Apply([new InterfaceRowViewModel(Descriptor(InterfaceAvailability.DriverReady))]);

        Assert.DoesNotContain(dashboard.Interfaces, row => row.Availability == InterfaceAvailability.Connected);
    }

    [Fact]
    public void VehicleViewModel_ShowsSensorsAsUnverified()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        registry.SelectProfile("audi-a3-8p-2007-bgu");
        var viewModel = new VehicleViewModel(registry);

        Assert.NotEmpty(viewModel.Sensors);
        Assert.All(viewModel.Sensors, row => Assert.Equal("Ej verifierat", row.SupportText));
        Assert.Equal("Inte läst från fordon", viewModel.VinText);
    }

    [Fact]
    public void VehicleProfileRegistry_CreateDefault_HasNoSelectedProfile()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        Assert.Null(registry.SelectedProfile);
        Assert.Equal(6, registry.Profiles.Count);
    }

    [Fact]
    public void DashboardViewModel_NullProfile_ShowsDisconnectedState()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var dashboard = new DashboardViewModel(registry, null, new LocalizationService());

        Assert.Contains("Inget fordon identifierat", dashboard.VehicleTitle);
        Assert.Contains("Identifiera fordonet automatiskt eller välj från katalogen", dashboard.VehicleSubtitle);
        Assert.Equal("—", dashboard.DrivetrainTitle);
        Assert.Contains("Inget fordon valt", dashboard.ProfileSourceText);
    }

    [Fact]
    public void VehicleViewModel_NullProfile_ShowsSelectPrompt()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var viewModel = new VehicleViewModel(registry, new LocalizationService());

        Assert.Contains("Inget fordon valt", viewModel.Title);
        Assert.Contains("Välj en fordonsprofil för att se specifikationer", viewModel.Subtitle);
        Assert.Equal("Inte läst från fordon", viewModel.VinText);
        Assert.Equal("—", viewModel.PlatformText);
        Assert.Empty(viewModel.Sensors);
        Assert.Contains("Välj en profil från katalogen eller identifiera fordonet automatiskt", viewModel.IdentitySourceText);
    }

    [Fact]
    public void VehicleSelectionViewModel_AutomaticIdentification_RequiresSession()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var vm = new VehicleSelectionViewModel(
            registry,
            sessions: null,
            uds: null,
            obd: null,
            new LocalizationService());

        Assert.False(vm.CanIdentify);
    }

    [Fact]
    public async Task VehicleSelectionViewModel_ManualSelection_SetsProfile()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var vm = new VehicleSelectionViewModel(
            registry,
            sessions: null,
            uds: null,
            obd: null,
            new LocalizationService());

        var profile = registry.Profiles[0];
        vm.SelectProfileCommand.Execute(profile);

        Assert.Same(profile, registry.SelectedProfile);
    }

    [Fact]
    public async Task VehicleSelectionViewModel_AutomaticIdentification_NoSession_DoesNotOpenSession()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var fakeSessions = new FakeDiagnosticSessionManager();
        var uds = new UdsService(fakeSessions);
        var fakeObd = new StubObdIIClient();

        var vm = new VehicleSelectionViewModel(
            registry,
            fakeSessions,
            uds,
            fakeObd,
            new LocalizationService());

        // CanIdentify should be false when no session is available
        Assert.False(vm.CanIdentify);
        Assert.True(vm.RequiresSession);

        // Execute identify command - should not throw and should not open a session
        await vm.IdentifyCommand.ExecuteAsync(null);

        // Should remain in Idle phase since CanIdentify is false
        Assert.Equal(VehicleSelectionViewModel.IdentificationPhase.Idle, vm.CurrentPhase);

        // Verify no session was opened (fake manager would throw if OpenSession was called)
    }

    [Fact]
    public void VehicleProfileRegistry_ProfileChange_ClearsStaleData()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var dashboard = new DashboardViewModel(registry, null, new LocalizationService());
        var vehicleView = new VehicleViewModel(registry, new LocalizationService());

        // Select first profile (BGU)
        registry.SelectProfile(registry.Profiles[0].EngineCode ?? "");
        Assert.NotNull(registry.SelectedProfile);
        Assert.Equal(registry.Profiles[0].Manufacturer + " " + registry.Profiles[0].Model, dashboard.VehicleTitle);
        Assert.NotEmpty(vehicleView.Sensors);

        // Select second profile (BSE) - same model, different engine code
        registry.SelectProfile(registry.Profiles[1].EngineCode ?? "");
        Assert.NotNull(registry.SelectedProfile);
        Assert.Equal(registry.Profiles[1].Manufacturer + " " + registry.Profiles[1].Model, dashboard.VehicleTitle);
        Assert.NotEmpty(vehicleView.Sensors);
        // Engine code should change from BGU to BSE
        Assert.DoesNotContain(registry.Profiles[0].EngineCode, dashboard.VehicleSubtitle);
    }

    [Fact]
    public void VehicleSelectionViewModel_ManualSelection_WorksWithoutSession()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var vm = new VehicleSelectionViewModel(
            registry,
            sessions: null,
            uds: null,
            obd: null,
            new LocalizationService());

        Assert.False(vm.CanIdentify);
        Assert.True(vm.IsSelectTabSelected == false || vm.IsIdentifyTabSelected == true);

        // Switch to manual tab
        vm.IsIdentifyTabSelected = false;
        Assert.True(vm.IsSelectTabSelected);

        // Select a profile - should work without session
        var profile = registry.Profiles[0];
        vm.SelectProfileCommand.Execute(profile);

        Assert.Same(profile, registry.SelectedProfile);
    }
}
