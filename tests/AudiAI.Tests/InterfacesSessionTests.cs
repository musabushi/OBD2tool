using AudiAI.App;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Tests.Pdu;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace AudiAI.Tests;

public sealed class InterfacesSessionTests
{
    [Fact]
    public async Task QualificationRequiresManualConnectAndPublishesOneKwpObservation()
    {
        var descriptor = new DiagnosticInterfaceDescriptor
        {
            Id = "vas6154", DisplayName = "VAS 6154A", Technology = "VAS 6154",
            Availability = InterfaceAvailability.DevicePresent, HasUnambiguousVasUsbDevice = true
        };
        var discovery = new FakeDiscoveryService(descriptor, Descriptor());
        var api = VwTp20IdentificationTests.Profile(forQualification: true);
        api.NextResponse = KwpIdentificationParserTests.QualifiedPayload();
        var manager = new DiagnosticSessionManager(discovery, "unused",
            (_, _) => throw new InvalidOperationException("Unexpected automatic connection"),
            tp20ApiFactory: () => api);
        var workspace = new DiagnosticWorkspace(VehicleProfileRegistry.CreateDefault(), manager);
        var view = new InterfacesViewModel(discovery, manager, workspace, qualifyVwTp20: true);

        await view.ScanAsync();
        Assert.Empty(api.Calls);
        var j2534 = Assert.Single(view.Interfaces, row => row.Technology == "J2534");
        await view.ConnectAsync(j2534);
        Assert.False(j2534.HasError);
        Assert.False(j2534.IsConnected);
        var vas = Assert.Single(view.Interfaces, row => row.Technology == "VAS 6154");
        await view.ConnectAsync(vas);
        Assert.True(vas.IsConnected);
        Assert.Contains("ECU 01 identifierad", view.ConnectionStatusText);
        var observation = Assert.IsType<KwpIdentificationObservation>(workspace.EcuIdentification);
        Assert.False(observation.IsSimulated);
        Assert.Equal(new byte[] { 0x1A, 0x9B }, Assert.Single(api.Sent));
        await view.DisconnectAsync(vas);
        Assert.Null(workspace.EcuIdentification);
        Assert.True(api.IsDisposed);
        await view.ConnectAsync(vas);
        Assert.False(vas.IsConnected);
        Assert.Single(api.Sent);
        Assert.Equal(1, api.Calls.Count(call => call == "StartChannel"));
    }

    [Fact]
    public async Task QualificationSuppressesDashboardAndLiveDataRefreshes()
    {
        var obd = new Mock<IOBDIIClient>(MockBehavior.Strict);
        var dashboard = new DashboardViewModel(VehicleProfileRegistry.CreateDefault(),
            new BatteryVoltageService(obd.Object), allowBatteryPolling: false);
        var liveData = new LiveDataViewModel(new LiveDataService(obd.Object), allowPolling: false);

        await dashboard.RefreshBatteryVoltageAsync();
        await liveData.RefreshStateAsync();
        await liveData.StartPollingAsync();
        await liveData.ReadNowAsync();

        Assert.False(liveData.IsPolling);
        obd.VerifyNoOtherCalls();
    }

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

    private static async Task<(InterfacesViewModel ViewModel, InterfaceRowViewModel Row, FakeSessionManager Manager)>
        CreateWithManagerAsync()
    {
        var manager = new FakeSessionManager();
        var viewModel = new InterfacesViewModel(new FakeDiscoveryService(Descriptor()), manager);
        await viewModel.RefreshAsync();
        return (viewModel, Assert.Single(viewModel.Interfaces), manager);
    }

    [Fact]
    public async Task ConnectAsync_OpensSessionAndMarksRowConnected()
    {
        var (viewModel, row, manager) = await CreateWithManagerAsync();

        await viewModel.ConnectAsync(row);

        Assert.True(row.IsConnected);
        Assert.Equal("Ansluten", row.SessionText);
        Assert.False(row.CanConnect);
        Assert.Equal(new[] { "j2534:Test" }, manager.Opened);
        Assert.Contains("Session öppnad", viewModel.ConnectionStatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnectAsync_FailureKeepsRowDisconnectedAndReportsError()
    {
        var (viewModel, row, manager) = await CreateWithManagerAsync();
        manager.OpenException = new InvalidOperationException("enheten svarar inte");

        await viewModel.ConnectAsync(row);

        Assert.False(row.IsConnected);
        Assert.Empty(manager.Opened);
        Assert.Contains("misslyckades", viewModel.ConnectionStatusText, StringComparison.Ordinal);
        Assert.Contains("enheten svarar inte", viewModel.ConnectionStatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DisconnectAsync_ClosesSessionAndClearsRowConnected()
    {
        var (viewModel, row, manager) = await CreateWithManagerAsync();
        await viewModel.ConnectAsync(row);

        await viewModel.DisconnectAsync(row);

        Assert.False(row.IsConnected);
        Assert.Equal(new[] { "j2534:Test" }, manager.Closed);
        Assert.Contains("stängd", viewModel.ConnectionStatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DisconnectAsync_WithoutOpenSessionReportsNoSessionAndDoesNotClose()
    {
        var (viewModel, row, manager) = await CreateWithManagerAsync();

        await viewModel.DisconnectAsync(row);

        Assert.False(row.IsConnected);
        Assert.Empty(manager.Closed);
        Assert.Contains("Ingen session", viewModel.ConnectionStatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefreshAsync_PreservesConnectedStateForOpenSession()
    {
        var (viewModel, row, _) = await CreateWithManagerAsync();
        await viewModel.ConnectAsync(row);

        await viewModel.RefreshAsync();

        var refreshed = Assert.Single(viewModel.Interfaces);
        Assert.True(refreshed.IsConnected);
        Assert.Equal("Ansluten", refreshed.SessionText);
        Assert.False(refreshed.CanConnect);
    }

    [Fact]
    public async Task ConnectAsync_WithoutManagerReportsUnavailableInsteadOfThrowing()
    {
        var viewModel = new InterfacesViewModel(new FakeDiscoveryService(Descriptor()));
        await viewModel.RefreshAsync();
        var row = Assert.Single(viewModel.Interfaces);

        await viewModel.ConnectAsync(row);

        Assert.False(row.IsConnected);
        Assert.Contains("inte tillgänglig", viewModel.ConnectionStatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void ServiceCollection_ResolvesSessionManagerAndInterfacesViewModel()
    {
        using var provider = AudiAI.App.App.ConfigureServices(new AppSettingsService());

        var manager = provider.GetRequiredService<IDiagnosticSessionManager>();
        var viewModel = provider.GetRequiredService<InterfacesViewModel>();

        Assert.NotNull(manager);
        Assert.NotNull(viewModel);
        Assert.Same(manager, provider.GetRequiredService<IDiagnosticSessionManager>());
    }

    [Theory]
    [InlineData(ObdQualificationMode.Vas, ObdQualificationScenario.HW04)]
    [InlineData(ObdQualificationMode.J2534, ObdQualificationScenario.HW10)]
    public void ObdQualification_DisablesAutomaticConnectionAndPollingInCompositionRoot(
        ObdQualificationMode mode,
        ObdQualificationScenario scenario)
    {
        using var provider = AudiAI.App.App.ConfigureServices(
            new AppSettingsService(),
            obdQualification: mode,
            obdScenario: scenario);

        var interfaces = provider.GetRequiredService<InterfacesViewModel>();
        var liveData = provider.GetRequiredService<LiveDataViewModel>();
        var policy = provider.GetRequiredService<ObdQualificationPolicy>();

        Assert.Equal(mode, policy.Mode);
        Assert.Equal(scenario, policy.Scenario);
        Assert.True(interfaces.IsQualification);
        Assert.False(interfaces.AutoConnect);
        Assert.False(liveData.CanPoll);
        Assert.Contains("automatisk trafik", interfaces.ConnectionStatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(ObdQualificationMode.Vas, ObdQualificationScenario.None)]
    [InlineData(ObdQualificationMode.J2534, ObdQualificationScenario.None)]
    [InlineData(ObdQualificationMode.Vas, ObdQualificationScenario.HW10)]
    [InlineData(ObdQualificationMode.J2534, ObdQualificationScenario.HW04)]
    public void ObdQualification_MissingOrMismatchedScenario_FailsClosedAtCompositionRoot(
        ObdQualificationMode mode,
        ObdQualificationScenario scenario)
    {
        Assert.Throws<NotSupportedException>(() => AudiAI.App.App.ConfigureServices(
            new AppSettingsService(),
            obdQualification: mode,
            obdScenario: scenario));
    }

    [Fact]
    public async Task StartupRefresh_DoesNotConnectOnItsOwn()
    {
        var (viewModel, row, manager) = await CreateWithManagerAsync();

        Assert.True(viewModel.AutoConnect);
        Assert.Empty(manager.Opened);
        Assert.False(row.IsConnected);
    }

    [Fact]
    public async Task ScanAsync_ConnectsAutomaticallyWhenEnabled()
    {
        var (viewModel, _, manager) = await CreateWithManagerAsync();

        await viewModel.ScanAsync();

        Assert.Equal(new[] { "j2534:Test" }, manager.Opened);
        Assert.True(Assert.Single(viewModel.Interfaces).IsConnected);
    }

    [Fact]
    public async Task ScanAsync_DoesNotConnectWhenAutoConnectIsOff()
    {
        var (viewModel, _, manager) = await CreateWithManagerAsync();
        viewModel.AutoConnect = false;

        await viewModel.ScanAsync();

        Assert.Empty(manager.Opened);
    }

    [Fact]
    public void Row_Shows32BitJ2534DriverAsReadyInsteadOfWrongArchitecture()
    {
        var descriptor = Descriptor() with
        {
            Availability = InterfaceAvailability.IncompatibleBitness,
            StatusReason = "Drivrutinen är x86 (32-bit)."
        };
        var row = new InterfaceRowViewModel(descriptor);

        Assert.Equal(InterfaceAvailability.DriverReady, row.DisplayAvailability);
        Assert.Equal("Redo (32-bitars brygga)", row.StatusText);
    }

    [Fact]
    public void Row_ShowsConnectedStateInGreenStateInsteadOfDriverState()
    {
        var row = new InterfaceRowViewModel(Descriptor())
        {
            IsConnected = true
        };

        Assert.Equal(InterfaceAvailability.Connected, row.StateAvailability);
        Assert.Equal("Ansluten", row.StateText);
    }

    private sealed class FakeSessionManager : IDiagnosticSessionManager
    {
        public List<string> Opened { get; } = [];
        public List<string> Closed { get; } = [];
        public Exception? OpenException { get; set; }

        public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DiagnosticInterfaceDescriptor>>([Descriptor()]);

        public Task<IDiagnosticSession> OpenSession(
            string interfaceId,
            CancellationToken cancellationToken = default)
        {
            if (OpenException is not null)
            {
                throw OpenException;
            }

            Opened.Add(interfaceId);
            return Task.FromResult<IDiagnosticSession>(new StubSession());
        }

        public Task<IDiagnosticSession> OpenUsbSessionAsync(
            string interfaceId,
            string usbDevicePath,
            CancellationToken cancellationToken = default) =>
            OpenSession(interfaceId, cancellationToken);

        public Task CloseSession(string interfaceId, CancellationToken cancellationToken = default)
        {
            Closed.Add(interfaceId);
            return Task.CompletedTask;
        }

        public Task<bool> TryGetSessionIsOpen(
            string interfaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Opened.Contains(interfaceId) && !Closed.Contains(interfaceId));

        public Task<ObdIIResult> SendObdRequestAsync(
            string interfaceId,
            ObdIIRequest request,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ObdIIResult.Failed("Fake response"));

        public Task<UdsResult> SendUdsRequestAsync(
            string interfaceId,
            int canId,
            byte[] payload,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UdsResult.Failed("not used"));

        public Task<int?> TryReadBatteryMillivoltsAsync(
            string interfaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<int?>(12_640);
    }

    private sealed class StubSession : IDiagnosticSession
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string InterfaceName => "Test";
        public bool IsOpen { get; private set; }
        public bool IsSimulated => true;

        public Task<OperationResult> OpenAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = true;
            return Task.FromResult(OperationResult.Ok());
        }

        public Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = false;
            return Task.FromResult(OperationResult.Ok());
        }

        public Task<ObdIIResult> SendObdRequestAsync(
            ObdIIRequest request,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ObdIIResult.Ok(new ObdIIResponse(request.Mode, request.Pid, Array.Empty<byte>())));

        public Task<UdsResult> SendUdsRequestAsync(
            int canId,
            byte[] payload,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UdsResult.Failed("not used"));

        public Task<int?> ReadBatteryMillivoltsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<int?>(IsOpen ? 12_640 : null);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
