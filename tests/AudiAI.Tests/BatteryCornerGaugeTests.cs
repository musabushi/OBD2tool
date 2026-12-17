using System.IO;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.AI;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Tests.ObdII;
using AudiAI.Vehicle;
using AudiAI.Vehicle.Vag;
using Moq;
using Xunit;

namespace AudiAI.Tests;

/// <summary>
/// The battery gauge in the window's top-right corner: it must show "–" with no open
/// session and the READ_VBATT reading once the user has connected a row. It must never
/// open a session by itself.
/// </summary>
public sealed class BatteryCornerGaugeTests
{
    private static DiagnosticInterfaceDescriptor Descriptor() => new()
    {
        Id = "j2534:Test",
        DisplayName = "Test PassThru",
        Technology = "J2534",
        Vendor = "Test",
        LibraryPath = @"C:\drivers\test.dll",
        Bitness = TransportBitness.X86,
        Availability = InterfaceAvailability.DriverReady,
        StatusReason = "Testorsak"
    };

    private static MainViewModel CreateMain(
        InterfacesViewModel interfaces,
        IDiagnosticSessionManager sessions)
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var fakeUds = new UdsService(sessions);
        var autoScan = new AutoScanViewModel(
            new AutoScanService(fakeUds, new Mock<Microsoft.Extensions.Logging.ILogger<AutoScanService>>().Object),
            sessions);
        var fakeClient = new StubObdIIClient();
        var readiness = new ReadinessViewModel(
            new ReadinessService(fakeClient, new Mock<Microsoft.Extensions.Logging.ILogger<ReadinessService>>().Object),
            fakeClient);
        var freezeFrame = new FreezeFrameViewModel(
            new FreezeFrameService(fakeClient, new Mock<Microsoft.Extensions.Logging.ILogger<FreezeFrameService>>().Object),
            fakeClient);
        var ecuIdentification = new EcuIdentificationViewModel(
            new EcuIdentificationService(new UdsService(sessions), new Mock<Microsoft.Extensions.Logging.ILogger<EcuIdentificationService>>().Object),
            fakeUds);

        return new MainViewModel(
            registry,
            new DashboardViewModel(registry, null, new LocalizationService()),
            interfaces,
            new VehicleViewModel(registry, new LocalizationService()),
            new DiagnosticsViewModel(fakeUds, ecus: null, localization: new LocalizationService()),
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
                new VagLabelLibrary(Path.Combine(Path.GetTempPath(), "audiai-battery-tests")),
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
                sessions,
                new UdsService(sessions),
                new StubObdIIClient(),
                new LocalizationService()),
            sessions);
    }

    [Fact]
    public async Task NoConnectedRow_GaugeShowsDashAndNeverOpensASession()
    {
        var interfaces = new InterfacesViewModel(new FakeDiscoveryService(Descriptor()));
        var sessions = new FakeSessionManager();
        var main = CreateMain(interfaces, sessions);

        await interfaces.RefreshAsync();
        await main.RefreshBatteryAsync();

        Assert.Equal("–", main.BatteryVoltageText);
        Assert.Equal(BatteryGaugeState.NoSession, main.BatteryState);
        Assert.Equal(0.0, main.BatteryFillHeight);
        Assert.Empty(sessions.Opened);
    }

    [Fact]
    public async Task ConnectedRow_GaugeShowsReadBatteryVoltage()
    {
        var sessions = new FakeSessionManager { BatteryMillivolts = 12_640 };
        var interfaces = new InterfacesViewModel(new FakeDiscoveryService(Descriptor()), sessions);
        var main = CreateMain(interfaces, sessions);

        await interfaces.ScanAsync(); // AutoConnect is on by default: opens the fake session
        Assert.Single(sessions.Opened);

        await main.RefreshBatteryAsync();

        Assert.Equal("12,6 V", main.BatteryVoltageText);
        Assert.Equal(BatteryGaugeState.Ok, main.BatteryState);
        Assert.True(main.BatteryFillHeight > 0.0);
    }

    [Fact]
    public async Task LowVoltage_GaugeGoesRed()
    {
        var sessions = new FakeSessionManager { BatteryMillivolts = 10_800 };
        var interfaces = new InterfacesViewModel(new FakeDiscoveryService(Descriptor()), sessions);
        var main = CreateMain(interfaces, sessions);

        await interfaces.ScanAsync();
        await main.RefreshBatteryAsync();

        Assert.Equal("10,8 V", main.BatteryVoltageText);
        Assert.Equal(BatteryGaugeState.Critical, main.BatteryState);
    }

    private sealed class FakeSessionManager : IDiagnosticSessionManager
    {
        public List<string> Opened { get; } = [];
        public int? BatteryMillivolts { get; set; }

        public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces(
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DiagnosticInterfaceDescriptor>>([Descriptor()]);

        public Task<IDiagnosticSession> OpenSession(string interfaceId, CancellationToken ct = default)
        {
            Opened.Add(interfaceId);
            return Task.FromResult<IDiagnosticSession>(new StubSession(BatteryMillivolts));
        }

        public Task<IDiagnosticSession> OpenUsbSessionAsync(string interfaceId, string usbDevicePath, CancellationToken ct = default) =>
            OpenSession(interfaceId, ct);

        public Task CloseSession(string interfaceId, CancellationToken ct = default) => Task.CompletedTask;

        public Task<bool> TryGetSessionIsOpen(string interfaceId, CancellationToken ct = default) =>
            Task.FromResult(Opened.Contains(interfaceId));

        public Task<ObdIIResult> SendObdRequestAsync(
            string interfaceId,
            ObdIIRequest request,
            TimeSpan? timeout = null,
            CancellationToken ct = default) =>
            Task.FromResult(ObdIIResult.Failed("not used"));

        public Task<UdsResult> SendUdsRequestAsync(
            string interfaceId,
            int canId,
            byte[] payload,
            TimeSpan? timeout = null,
            CancellationToken ct = default) =>
            Task.FromResult(UdsResult.Failed("not used"));

        public Task<int?> TryReadBatteryMillivoltsAsync(string interfaceId, CancellationToken ct = default) =>
            Task.FromResult(BatteryMillivolts);
    }

    private sealed class StubSession : IDiagnosticSession
    {
        private readonly int? _millivolts;

        public StubSession(int? millivolts) => _millivolts = millivolts;

        public Guid Id { get; } = Guid.NewGuid();
        public string InterfaceName => "Test";
        public bool IsOpen => true;
        public bool IsSimulated => true;

        public Task<OperationResult> OpenAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(OperationResult.Ok());

        public Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(OperationResult.Ok());

        public Task<ObdIIResult> SendObdRequestAsync(
            ObdIIRequest request,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ObdIIResult.Failed("not used"));

        public Task<UdsResult> SendUdsRequestAsync(
            int canId,
            byte[] payload,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UdsResult.Failed("not used"));

        public Task<int?> ReadBatteryMillivoltsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_millivolts);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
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
}
