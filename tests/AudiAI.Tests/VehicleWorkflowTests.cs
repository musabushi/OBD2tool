using System.Text;
using System.Windows.Data;
using System.Windows.Threading;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using Moq;
using Xunit;

namespace AudiAI.Tests;

public sealed class VehicleWorkflowTests
{
    // Test-only VINs. The known vector uses the model and year positions in the Audi filing.
    private const string KnownVin = "WAUZZZ8PZ7A000001";
    private const string UnknownVin = "XXX00000000000001";

    [Fact]
    public Task ManualSelectionGroupsFiltersAndKeepsProfilesWithTheSameEngineDistinct() => OnStaAsync(() =>
    {
        var fixture = new Fixture();
        var original = fixture.Registry.Profiles[0];
        var variant = original with { Transmission = "Automatic" };
        fixture.Registry.Register("test-profile-automatic", variant);
        var selector = fixture.CreateSelector();

        selector.IsSelectTabSelected = true;
        Assert.False(selector.IsIdentifyTabSelected);
        Assert.True(selector.IsSelectTabSelected);
        selector.CatalogSearchText = "2007";
        var group = Assert.IsAssignableFrom<CollectionViewGroup>(Assert.Single(selector.FilteredCatalog.Groups!.Cast<object>()));
        Assert.Equal("Audi", group.Name);
        Assert.Contains(variant, group.Items);
        selector.SelectProfileCommand.Execute(variant);

        Assert.Same(variant, fixture.Registry.SelectedProfile);
        fixture.AssertNoOpen();
        return Task.CompletedTask;
    });

    [Fact]
    public Task IdentificationRequiresExplicitSelectionOfAnOpenSession() => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        // A session supplied by the manager is insufficient until it is selected in the workspace.
        fixture.CurrentSession = CreateSession().Object;
        var selector = fixture.CreateSelector();
        Assert.False(selector.IdentifyCommand.CanExecute(null));
        await selector.IdentifyCommand.ExecuteAsync(null);
        Assert.Empty(selector.VinText);
        fixture.AssertNoOpen();
    });

    [Fact]
    public void WorkspacePreservesSimulatorProvenanceWithoutAUdsRoute()
    {
        var fixture = new Fixture();
        var session = CreateSession(simulated: true);
        session.SetupGet(s => s.UdsReadRoute).Returns((UdsReadRoute?)null);
        fixture.Activate(session.Object);

        Assert.True(fixture.Workspace.IsSimulated);

        fixture.CurrentSession = null;
        Assert.False(fixture.Workspace.IsSimulated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkspaceStoresKwpIdentityWithTheCurrentSessionProvenance(bool simulated)
    {
        var fixture = new Fixture();
        var session = CreateKwpSession(simulated);
        session.Setup(s => s.ReadIdentificationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(KwpResult());
        fixture.Activate(session.Object);

        Assert.True((await fixture.Workspace.ReadKwpIdentificationAsync(session.Object)).Success);
        var observation = Assert.IsType<KwpIdentificationObservation>(fixture.Workspace.EcuIdentification);
        Assert.Equal(session.Object.Id, observation.SessionId);
        Assert.Equal("test", observation.InterfaceId);
        Assert.Equal(simulated, observation.IsSimulated);
        Assert.Equal(1u, observation.Evidence.Urid);
        Assert.Null(fixture.Workspace.Identity);
        Assert.Null(fixture.Registry.SelectedProfile);
        fixture.CurrentSession = null;
        fixture.Workspace.UpdateSession(null);
        Assert.Null(fixture.Workspace.EcuIdentification);
        fixture.AssertNoOpen();
    }

    [Fact]
    public async Task WorkspaceDiscardsKwpResponseFromReplacedSession()
    {
        var fixture = new Fixture();
        var original = CreateKwpSession(false);
        var pending = new TaskCompletionSource<KwpIdentificationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        original.Setup(s => s.ReadIdentificationAsync(It.IsAny<CancellationToken>())).Returns(pending.Task);
        fixture.Activate(original.Object);
        var operation = fixture.Workspace.ReadKwpIdentificationAsync(original.Object);

        var replacement = CreateKwpSession(true);
        replacement.Setup(s => s.ReadIdentificationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(KwpResult());
        fixture.Activate(replacement.Object);
        Assert.True((await fixture.Workspace.ReadKwpIdentificationAsync(replacement.Object)).Success);
        pending.SetResult(KwpResult());

        Assert.Equal(DiagnosticReadFailure.Cancelled, (await operation).Failure);
        var observation = Assert.IsType<KwpIdentificationObservation>(fixture.Workspace.EcuIdentification);
        Assert.Equal(replacement.Object.Id, observation.SessionId);
        Assert.True(observation.IsSimulated);
    }

    private static Mock<IKwpIdentificationSession> CreateKwpSession(bool simulated)
    {
        var session = new Mock<IKwpIdentificationSession>();
        session.SetupGet(s => s.Id).Returns(Guid.NewGuid());
        session.SetupGet(s => s.IsOpen).Returns(true);
        session.SetupGet(s => s.IsSimulated).Returns(simulated);
        return session;
    }

    private static KwpIdentificationResult KwpResult() =>
        new(DiagnosticReadFailure.None, "", new("PART", "ECU", "0000"),
            new("VW TP2.0", 1, 0x4017, 42, 1, TimeSpan.Zero, DateTimeOffset.UnixEpoch));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ObdFallbackDecodesParsedPayloadWithOrWithoutCountByte(bool includeCount) => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        var session = CreateSession(simulated: true);
        session.Setup(s => s.SendUdsRequestAsync(0x7E0, It.IsAny<byte[]>(), It.IsAny<TimeSpan?>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(UdsResult.Failed("UDS unavailable"));
        var vinBytes = Encoding.ASCII.GetBytes(KnownVin);
        byte[] data = includeCount ? [0x01, .. vinBytes] : vinBytes;
        SetupObd(session, () => Task.FromResult(ObdIIResult.Ok(new(0x49, 0x02, data))));
        fixture.Activate(session.Object);
        var selector = fixture.CreateSelector();

        await selector.IdentifyCommand.ExecuteAsync(null);
        Assert.Equal(KnownVin, selector.VinText);
        Assert.Null(fixture.Registry.SelectedProfile);
        // Now matches 2 profiles: BGU and BSE (both A3 8P 2007)
        var matched = Assert.Single(selector.MatchedProfiles, p => p.EngineCode == "BGU");
        selector.ConfirmMatchCommand.Execute(matched);

        Assert.NotNull(fixture.Registry.SelectedProfile);
        var identity = Assert.IsType<VehicleIdentityObservation>(fixture.Workspace.Identity);
        Assert.Equal(session.Object.Id, identity.SessionId);
        Assert.Equal(KnownVin, identity.Vin);
        Assert.Equal("OBD-II", identity.Method);
        Assert.True(identity.IsSimulated);
        fixture.AssertNoOpen();
    });

    [Fact]
    public Task UnknownVinRemainsAnObservationWithoutSelectingAProfile() => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        var session = CreateSession();
        SetupObd(session, () => Task.FromResult(PositiveVin(UnknownVin)));
        fixture.Activate(session.Object);
        var selector = fixture.CreateSelector();
        await selector.IdentifyCommand.ExecuteAsync(null);

        Assert.Equal(VehicleSelectionViewModel.IdentificationPhase.NoMatch, selector.CurrentPhase);
        Assert.Equal(UnknownVin, selector.VinText);
        Assert.Empty(selector.MatchedProfiles);
        Assert.Null(fixture.Registry.SelectedProfile);
    });

    [Fact]
    public Task AmbiguousModelCandidatesRequireAnExplicitChoiceAndUdsDoesNotFallBack() => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        var variant = fixture.Registry.Profiles[0] with { Transmission = "Automatic" };
        fixture.Registry.Register("test-profile-automatic", variant);
        var session = CreateSession();
        session.SetupGet(s => s.UdsReadRoute).Returns(new UdsReadRoute(0x7E0, 0x7E8, "Test"));
        session.Setup(s => s.SendUdsRequestAsync(0x7E0, It.Is<byte[]>(data => data.SequenceEqual(new byte[] { 0x22, 0xF1, 0x90 })),
            It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(UdsResult.Ok([0x62, 0xF1, 0x90, .. Encoding.ASCII.GetBytes(KnownVin)]));
        fixture.Activate(session.Object);
        var selector = fixture.CreateSelector();
        await selector.IdentifyCommand.ExecuteAsync(null);

        // Now matches 3 profiles: BGU (manual), BSE (manual), and BGU variant (automatic)
        Assert.Equal(3, selector.MatchedProfiles.Count);
        var localizedMatchChanged = false;
        selector.PropertyChanged += (_, args) => localizedMatchChanged |= args.PropertyName == nameof(selector.MatchText);
        selector.Text.SetCulture("en-US");
        Assert.True(localizedMatchChanged);
        Assert.StartsWith("Several catalogue profiles match", selector.MatchText, StringComparison.Ordinal);
        Assert.Null(fixture.Registry.SelectedProfile);
        session.Verify(s => s.SendObdRequestAsync(It.IsAny<ObdIIRequest>(), It.IsAny<TimeSpan?>(),
            It.IsAny<CancellationToken>()), Times.Never);
        selector.ConfirmMatchCommand.Execute(variant);
        Assert.Same(variant, fixture.Registry.SelectedProfile);
        Assert.Equal("UDS", fixture.Workspace.Identity?.Method);
    });

    [Theory]
    [InlineData(0x41, 0x02, KnownVin)]
    [InlineData(0x49, 0x03, KnownVin)]
    [InlineData(0x49, 0x02, "WAUZZZ8PZ7A00000I")]
    [InlineData(0x49, 0x02, "WAUZZZ8P")]
    public Task WrongServicePidOrMalformedVinDoesNotBecomeIdentity(int mode, int pid, string vin) => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        var session = CreateSession();
        SetupObd(session, () => Task.FromResult(ObdIIResult.Ok(new((byte)mode, (byte)pid, Encoding.ASCII.GetBytes(vin)))));
        fixture.Activate(session.Object);

        var selector = fixture.CreateSelector();
        await selector.IdentifyCommand.ExecuteAsync(null);

        Assert.Equal(VehicleSelectionViewModel.IdentificationPhase.Error, selector.CurrentPhase);
        Assert.Empty(selector.VinText);
        Assert.Null(fixture.Workspace.Identity);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CancellationAndSessionReplacementBothDiscardLateVin(bool replaceSession) => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        var session = CreateSession();
        var response = new TaskCompletionSource<ObdIIResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken observed = default;
        session.Setup(s => s.SendObdRequestAsync(It.IsAny<ObdIIRequest>(), It.IsAny<TimeSpan?>(),
            It.IsAny<CancellationToken>())).Returns((ObdIIRequest request, TimeSpan? timeout, CancellationToken token) =>
            {
                observed = token;
                return response.Task;
            });
        fixture.Activate(session.Object);
        var selector = fixture.CreateSelector();
        var pending = selector.IdentifyCommand.ExecuteAsync(null);

        Assert.Equal(VehicleSelectionViewModel.IdentificationPhase.ReadingVin, selector.CurrentPhase);
        if (replaceSession) fixture.Activate(CreateSession().Object);
        else selector.IdentifyCancelCommand.Execute(null);
        Assert.True(observed.IsCancellationRequested);
        response.SetResult(PositiveVin(KnownVin));
        await pending;

        Assert.Equal(VehicleSelectionViewModel.IdentificationPhase.Idle, selector.CurrentPhase);
        Assert.Empty(selector.MatchedProfiles);
        Assert.Empty(selector.VinText);
        Assert.Null(fixture.Workspace.Identity);
    });

    [Fact]
    public Task ProfileChangePreventsLateAiResultFromBeingDisplayed() => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        fixture.Activate(CreateSession().Object);
        var vehicle = fixture.Registry.Profiles[0];
        fixture.Registry.TrySelect(vehicle);
        var snapshot = new FakeSnapshotService
        {
            IsOpen = true,
            Result = new(ReadingStatus.Live, new DiagnosticSnapshot(vehicle, null, [], [], DateTimeOffset.UtcNow), "")
        };
        var analyzer = new Mock<IAiMechanicService>();
        var result = new TaskCompletionSource<AiMechanicResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        analyzer.Setup(service => service.AnalyzeAsync(It.IsAny<AiMechanicRequest>(), It.IsAny<CancellationToken>()))
            .Returns(result.Task);
        var view = new AiMechanicViewModel(snapshot, analyzer.Object, fixture.Registry) { Workspace = fixture.Workspace };
        fixture.Workspace.Changed += (_, _) => view.ResetWorkspace();
        await view.RefreshStateAsync();
        var pending = view.AnalyzeAsync();
        analyzer.Verify(service => service.AnalyzeAsync(It.IsAny<AiMechanicRequest>(), It.IsAny<CancellationToken>()), Times.Once);

        fixture.Registry.TrySelect(fixture.Registry.Profiles[1]);
        result.SetResult(new AiMechanicResult(true, "Old analysis"));
        await pending;

        Assert.Empty(view.SummaryText);
        Assert.False(view.IsAnalyzing);
    });

    [Fact]
    public Task SessionChangePreventsLateScanFromRestoringRowsOrReport() => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        var session = CreateSession();
        fixture.Activate(session.Object);
        var route = new UdsReadRoute(0x7E0, 0x7E8, "Test");
        var source = new AutoScanSource(session.Object.Id, "test", "Test", route);
        var context = new UdsReadContext(session.Object, source);
        var scan = new Mock<IAutoScanService>();
        scan.Setup(s => s.FindReadContextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(context);
        var result = new TaskCompletionSource<AutoScanResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        scan.Setup(s => s.RunAsync(context, It.IsAny<CancellationToken>())).Returns(result.Task);
        var page = new AutoScanViewModel(scan.Object, fixture.Manager.Object) { Workspace = fixture.Workspace };
        fixture.Workspace.Changed += (_, _) => page.ResetWorkspace();
        await page.RefreshStateAsync();
        var pending = page.StartScanCommand.ExecuteAsync(null);
        scan.Verify(s => s.RunAsync(context, It.IsAny<CancellationToken>()), Times.Once);

        fixture.Activate(CreateSession().Object);
        var now = DateTimeOffset.UtcNow;
        result.SetResult(new AutoScanResult([new(0x7E0, "Previous ECU", KnownVin, 0, AutoScanEcuStatus.Ok, "")],
            "previous-report", now, now) { Source = source });
        await pending;

        Assert.Empty(page.Rows);
        Assert.Null(page.LastResult);
        Assert.Null(page.ReportPath);
    });

    [Fact]
    public Task ReplacingSessionClearsLiveHistoryAndDropsLateSensorReading() => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        var session = CreateSession();
        fixture.Activate(session.Object);
        var sensor = AudiAI.Vehicle.ObdSensorCatalogue.Create().Single(item => item.Key == "engine.rpm");
        var response = new TaskCompletionSource<ObdIIResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var rpm = ObdIIResult.Ok(new(0x41, 0x0C, [0x0B, 0xB8]));
        // ObdRequestBoundary will request PID 0x00 first for bitmap support
        session.Setup(s => s.SendObdRequestAsync(It.Is<ObdIIRequest>(request => request.Mode == 1 && request.Pid == 0x00),
            It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ObdIIResult.Ok(new ObdIIResponse(0x41, 0x00, [0x00, 0x10, 0x00, 0x00]))); // announces PID 0x0C
        session.Setup(s => s.SendObdRequestAsync(It.Is<ObdIIRequest>(request => request.Mode == 1 && request.Pid == 0x0C),
            It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>())).Returns(() =>
                ++calls == 1 ? Task.FromResult(rpm) : response.Task);
        var page = new LiveDataViewModel(new LiveDataService(new WorkspaceObdClient(fixture.Workspace)), [sensor])
        {
            Workspace = fixture.Workspace
        };
        fixture.Workspace.Changed += (_, _) => page.ResetWorkspace();
        await page.RefreshAsync();
        var tile = Assert.Single(page.Tiles);
        Assert.Single(tile.History);

        var pending = page.RefreshAsync();
        Assert.Equal(2, calls);
        fixture.Activate(CreateSession().Object);
        Assert.Empty(tile.History);
        response.SetResult(rpm);
        await pending;

        Assert.Equal(ReadingStatus.Disconnected, tile.Status);
        Assert.Empty(tile.History);
    });

    [Fact]
    public Task ReplacingSessionDropsLateFaultCodeResult() => OnStaAsync(async () =>
    {
        var fixture = new Fixture();
        var session = CreateSession();
        session.SetupGet(s => s.UdsReadRoute).Returns(new UdsReadRoute(0x7E0, 0x7E8, "Test"));
        fixture.Activate(session.Object);
        var response = new TaskCompletionSource<UdsResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Setup(s => s.SendUdsRequestAsync(0x7E0, It.IsAny<byte[]>(), It.IsAny<TimeSpan?>(),
            It.IsAny<CancellationToken>())).Returns(response.Task);
        var uds = new UdsService(fixture.Manager.Object);
        var view = new DiagnosticsViewModel(uds) { Workspace = fixture.Workspace };
        fixture.Workspace.Changed += (_, _) => view.ResetWorkspace();

        var pending = view.ReadUdsDtcsAsync();
        session.Verify(s => s.SendUdsRequestAsync(0x7E0, It.IsAny<byte[]>(), It.IsAny<TimeSpan?>(),
            It.IsAny<CancellationToken>()), Times.Once);
        fixture.Activate(CreateSession().Object);
        response.SetResult(UdsResult.Ok([0x59, 0x02, 0xFF, 0x03, 0, 0, 0x18]));
        await pending;

        Assert.Empty(view.Dtcs);
        Assert.Equal(FaultReadState.NotRead, view.ReadState);
    });

    private static ObdIIResult PositiveVin(string vin) =>
        ObdIIResult.Ok(new(0x49, 0x02, [0x01, .. Encoding.ASCII.GetBytes(vin)]));

    private static void SetupObd(Mock<IDiagnosticSession> session, Func<Task<ObdIIResult>> response)
    {
        // ISO 15031-5: Mode 09 PID 0x00 must advertise PID 0x02 before the VIN is requested.
        session.Setup(s => s.SendObdRequestAsync(
                It.Is<ObdIIRequest>(request => request.Mode == 0x09 && request.Pid == 0x00),
                It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ObdIIResult.Ok(new ObdIIResponse(0x49, 0x00, [0x40, 0x00, 0x00, 0x00])));
        session.Setup(s => s.SendObdRequestAsync(
                It.Is<ObdIIRequest>(request => request.Mode == 0x09 && request.Pid == 0x02),
                It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .Returns(response);
    }

    private static Mock<IDiagnosticSession> CreateSession(bool simulated = false)
    {
        var session = new Mock<IDiagnosticSession>();
        session.SetupGet(s => s.Id).Returns(Guid.NewGuid());
        session.SetupGet(s => s.IsOpen).Returns(true);
        session.SetupGet(s => s.IsSimulated).Returns(simulated);
        if (simulated) session.SetupGet(s => s.UdsReadRoute).Returns(new UdsReadRoute(0x7E0, 0x7E8, "Test", true));
        else session.SetupGet(s => s.UdsReadRoute).Returns((UdsReadRoute?)null);
        return session;
    }

    private static Task OnStaAsync(Func<Task> test)
    {
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.InvokeAsync(async () =>
            {
                try { await test(); completed.TrySetResult(); }
                catch (Exception ex) { completed.TrySetException(ex); }
                finally { dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
            });
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completed.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    private sealed class Fixture
    {
        internal readonly Mock<IDiagnosticSessionManager> Manager = new();
        internal readonly VehicleProfileRegistry Registry = VehicleProfileRegistry.CreateDefault();
        internal readonly DiagnosticWorkspace Workspace;
        internal IDiagnosticSession? CurrentSession;

        internal Fixture()
        {
            Manager.Setup(m => m.TryGetOpenSession("test")).Returns(() => CurrentSession);
            Manager.Setup(m => m.GetAvailableInterfaces(It.IsAny<CancellationToken>()))
                .ReturnsAsync([new DiagnosticInterfaceDescriptor { Id = "test", DisplayName = "Test", Technology = "Fake" }]);
            Workspace = new DiagnosticWorkspace(Registry, Manager.Object);
        }

        internal void Activate(IDiagnosticSession session)
        {
            CurrentSession = session;
            Workspace.UpdateSession("test");
        }

        internal VehicleSelectionViewModel CreateSelector() =>
            new(Registry, Manager.Object, new UdsService(Manager.Object), workspace: Workspace);

        internal void AssertNoOpen() =>
            Manager.Verify(m => m.OpenSession(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
