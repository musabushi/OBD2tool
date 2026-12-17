using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Bridge;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Tests.Pdu;
using Moq;
using Xunit;

namespace AudiAI.Tests.Sessions;

public sealed class DiagnosticSessionManagerTests
{
    private static DiagnosticInterfaceDescriptor QualifiedVas(bool usb = true) => new()
    {
        Id = "vas6154", DisplayName = "VAS 6154", Technology = "VAS 6154",
        HasUnambiguousVasUsbDevice = usb
    };

    [Fact]
    public async Task Tp20OwnsTheSelectedInterfaceUntilClosedAndStaleCloseCannotAffectReplacement()
    {
        var firstApi = VwTp20IdentificationTests.Profile(forQualification: true);
        var secondApi = VwTp20IdentificationTests.Profile(forQualification: true);
        var apis = new Queue<FakePduApi>([firstApi, secondApi]);
        var manager = new DiagnosticSessionManager(new FakeDiscoveryService(QualifiedVas()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => throw new InvalidOperationException("Unexpected ISO-TP"),
            tp20ApiFactory: () => apis.Dequeue());

        var first = await manager.OpenQualifiedTp20Session("vas6154");
        Assert.Same(first, manager.TryGetOpenSession("vas6154"));
        Assert.Empty(firstApi.Sent);
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.OpenQualifiedTp20Session("vas6154"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.OpenSession("vas6154"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.OpenUsbSessionAsync("vas6154", "unused"));
        Assert.Single(apis);

        await manager.CloseSessionIfCurrentAsync("vas6154", first);
        Assert.True(firstApi.IsDisposed);
        var second = await manager.OpenQualifiedTp20Session("vas6154");
        Assert.NotEqual(first.Id, second.Id);
        await manager.CloseSessionIfCurrentAsync("vas6154", first);
        Assert.Same(second, manager.TryGetOpenSession("vas6154"));
        await manager.CloseSession("vas6154");
        Assert.True(secondApi.IsDisposed);
    }

    [Fact]
    public async Task Tp20WithoutUniqueUsbNeverLoadsAnApi()
    {
        var manager = new DiagnosticSessionManager(new FakeDiscoveryService(QualifiedVas(usb: false)), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            tp20ApiFactory: () => throw new InvalidOperationException("Unexpected API load"));

        await Assert.ThrowsAsync<NotSupportedException>(() => manager.OpenQualifiedTp20Session("vas6154"));
        Assert.Null(manager.TryGetOpenSession("vas6154"));
    }

    [Fact]
    public async Task FailedTp20OpenPreservesNativeCodeWithoutFallback()
    {
        var api = VwTp20IdentificationTests.Profile(forQualification: true);
        api.StartChannelResult = 0x63;
        var manager = new DiagnosticSessionManager(new FakeDiscoveryService(QualifiedVas()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => throw new InvalidOperationException("Unexpected fallback"),
            tp20ApiFactory: () => api);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => manager.OpenQualifiedTp20Session("vas6154"));
        Assert.Contains("0x00000063", error.Message);
        Assert.Null(manager.TryGetOpenSession("vas6154"));
        Assert.True(api.IsDisposed);
        Assert.Empty(api.Sent);
    }

    [Fact]
    public async Task QualificationResourceMismatchStopsBeforeLinkCreation()
    {
        var api = VwTp20IdentificationTests.Profile();
        await using var manager = new DiagnosticSessionManager(new FakeDiscoveryService(QualifiedVas()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"), tp20ApiFactory: () => api);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => manager.OpenQualifiedTp20Session("vas6154"));

        Assert.Contains("0x30030005", error.Message);
        Assert.Contains("0x00004017", error.Message);
        Assert.DoesNotContain(api.Calls, call => call.StartsWith("CreateComLogicalLink", StringComparison.Ordinal));
        Assert.DoesNotContain("StartChannel", api.Calls);
        Assert.Empty(api.Sent);
        Assert.Contains("Destruct", api.Calls);
        Assert.True(api.IsDisposed);
    }

    [Fact]
    public async Task ManagerShutdownDisposesAnOpenTp20Channel()
    {
        var api = VwTp20IdentificationTests.Profile(forQualification: true);
        await using var manager = new DiagnosticSessionManager(new FakeDiscoveryService(QualifiedVas()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"), tp20ApiFactory: () => api);
        var session = await manager.OpenQualifiedTp20Session("vas6154");

        await manager.DisposeAsync();

        Assert.False(session.IsOpen);
        Assert.True(api.IsDisposed);
        Assert.Equal(1, api.Calls.Count(call => call == "Destruct"));
        Assert.Null(manager.TryGetOpenSession("vas6154"));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => manager.OpenQualifiedTp20Session("vas6154"));
    }

    [Fact]
    public async Task Manager_OnlyOneInterface_AutoSelects()
    {
        var descriptor = new DiagnosticInterfaceDescriptor
        {
            Id = "j2534:MongoosePro JLR",
            DisplayName = "MongoosePro JLR",
            Technology = "J2534",
            Vendor = "Test",
            LibraryPath = @"C:\drivers\mjpr.dll",
        };
        var discovery = new FakeDiscoveryService(descriptor);

        var (client, serverTask) = CreateBridgeChain();
        var manager = new DiagnosticSessionManager(
            discovery,
            @"C:\tools\AudiAI.Bridge32.exe",
            (_, _) => client,
            vasHost: "127.0.0.1",
            vasPort: 13400);

        var interfaces = await manager.GetAvailableInterfaces();
        Assert.Single(interfaces);
        Assert.Equal("j2534:MongoosePro JLR", interfaces[0].Id);
        Assert.Equal("J2534", interfaces[0].Technology);

        var session = await manager.OpenSession("j2534:MongoosePro JLR");
        Assert.True(session.IsOpen);
        Assert.Equal("J2534", session.InterfaceName);

        await manager.CloseSession("j2534:MongoosePro JLR");
        Assert.False(session.IsOpen);

        await serverTask;
    }

    [Fact]
    public async Task Manager_TwoInterfaces_ListedSeparately_NeverOpenAtOnce()
    {
        var j2534Descriptor = new DiagnosticInterfaceDescriptor
        {
            Id = "j2534:MongoosePro JLR",
            DisplayName = "MongoosePro JLR",
            Technology = "J2534",
        };
        var vasDescriptor = new DiagnosticInterfaceDescriptor
        {
            Id = "vas6154",
            DisplayName = "VAS 6154",
            Technology = "VAS 6154",
        };
        var discovery = new FakeDiscoveryService(j2534Descriptor, vasDescriptor);

        var (j2534Client, j2534ServerTask) = CreateBridgeChain();

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var vasPort = ((IPEndPoint)listener.LocalEndpoint).Port;

        var manager = new DiagnosticSessionManager(
            discovery,
            @"C:\tools\AudiAI.Bridge32.exe",
            (_, _) => j2534Client,
            vasHost: "127.0.0.1",
            vasPort: vasPort);

        var interfaces = await manager.GetAvailableInterfaces();
        Assert.Equal(2, interfaces.Count);
        Assert.Contains(interfaces, i => i.Technology == "J2534");
        Assert.Contains(interfaces, i => i.Technology == "VAS 6154");

        // Open one; opening a second while one is active is rejected — cables are never mixed.
        var j2534Session = await manager.OpenSession("j2534:MongoosePro JLR");
        Assert.True(j2534Session.IsOpen);
        Assert.Equal("J2534", j2534Session.InterfaceName);

        var second = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            manager.OpenSession("vas6154"));
        Assert.Contains("already open", second.Message);

        // Close the first; now the second may open. Never both simultaneously.
        await manager.CloseSession("j2534:MongoosePro JLR");
        Assert.False(j2534Session.IsOpen);

        using var vasTcp = new TcpClient();
        await vasTcp.ConnectAsync("127.0.0.1", vasPort);
        vasTcp.Dispose();

        var vasSession = await manager.OpenSession("vas6154");
        Assert.True(vasSession.IsOpen);
        Assert.Equal("VAS 6154", vasSession.InterfaceName);

        await manager.CloseSession("vas6154");
        Assert.False(vasSession.IsOpen);

        await j2534ServerTask;
    }

    [Fact]
    public async Task Manager_PassesTheInterfacesOwnDriverDllToTheBridgeHost()
    {
        var descriptor = new DiagnosticInterfaceDescriptor
        {
            Id = "j2534:Test",
            DisplayName = "Test",
            Technology = "J2534",
            LibraryPath = @"C:\drivers\monpj432.dll",
        };
        var discovery = new FakeDiscoveryService(descriptor);
        var (client, serverTask) = CreateBridgeChain();

        string? receivedExe = null;
        string? receivedDll = null;

        var manager = new DiagnosticSessionManager(
            discovery,
            @"C:\tools\AudiAI.J2534Host.exe",
            (exe, dll) =>
            {
                receivedExe = exe;
                receivedDll = dll;
                return client;
            },
            vasHost: "127.0.0.1");

        await manager.OpenSession("j2534:Test");

        Assert.Equal(@"C:\tools\AudiAI.J2534Host.exe", receivedExe);
        Assert.Equal(@"C:\drivers\monpj432.dll", receivedDll);

        await manager.CloseSession("j2534:Test");
        await serverTask;
    }

    [Fact]
    public async Task TryReadBatteryMillivolts_NullWithoutSession_ValueWithOpenSession()
    {
        var descriptor = new DiagnosticInterfaceDescriptor
        {
            Id = "j2534:MongoosePro JLR",
            DisplayName = "MongoosePro JLR",
            Technology = "J2534",
            LibraryPath = @"C:\drivers\mjpr.dll",
        };
        var discovery = new FakeDiscoveryService(descriptor);

        var (client, serverTask) = CreateBridgeChain();
        var manager = new DiagnosticSessionManager(
            discovery,
            @"C:\tools\AudiAI.Bridge32.exe",
            (_, _) => client);

        // No session open: null, and nothing is opened implicitly.
        Assert.Null(await manager.TryReadBatteryMillivoltsAsync("j2534:MongoosePro JLR"));

        await manager.OpenSession("j2534:MongoosePro JLR");
        Assert.Equal(12_640, await manager.TryReadBatteryMillivoltsAsync("j2534:MongoosePro JLR"));

        await manager.CloseSession("j2534:MongoosePro JLR");
        Assert.Null(await manager.TryReadBatteryMillivoltsAsync("j2534:MongoosePro JLR"));

        await serverTask;
    }

    [Fact]
    public async Task Manager_PrefersPduApi_ForVas6154()
    {
        var descriptor = new DiagnosticInterfaceDescriptor
        {
            Id = "vas6154",
            DisplayName = "VAS 6154",
            Technology = "VAS 6154",
        };
        var discovery = new FakeDiscoveryService(descriptor);
        var api = new FakePduApi();

        var manager = new DiagnosticSessionManager(
            discovery,
            @"C:\tools\AudiAI.Bridge32.exe",
            (_, _) => throw new InvalidOperationException("J2534 must not be used for VAS."),
            pduApiFactory: () => api);

        var session = await manager.OpenSession("vas6154");

        Assert.True(session.IsOpen);
        Assert.Equal("VAS 6154", session.InterfaceName);
        Assert.Contains("Connect", api.Calls);

        await manager.CloseSession("vas6154");
        Assert.False(session.IsOpen);
        Assert.Contains("Destruct", api.Calls);
        Assert.True(api.IsDisposed);
    }

    [Fact]
    public async Task Manager_FallsBackToTcp_WhenPduApiCannotOpen()
    {
        var descriptor = new DiagnosticInterfaceDescriptor
        {
            Id = "vas6154",
            DisplayName = "VAS 6154",
            Technology = "VAS 6154",
        };
        var discovery = new FakeDiscoveryService(descriptor);
        var api = new FakePduApi();
        api.Modules.Clear();

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var vasPort = ((IPEndPoint)listener.LocalEndpoint).Port;

        var manager = new DiagnosticSessionManager(
            discovery,
            @"C:\tools\AudiAI.Bridge32.exe",
            (_, _) => throw new InvalidOperationException("J2534 must not be used for VAS."),
            vasHost: "127.0.0.1",
            vasPort: vasPort,
            pduApiFactory: () => api);

        var session = await manager.OpenSession("vas6154");

        Assert.True(session.IsOpen);
        Assert.IsType<Vas6154DiagnosticSession>(session);
        Assert.DoesNotContain("Connect", api.Calls);

        await manager.CloseSession("vas6154");
    }

    [Fact]
    public async Task Manager_DoesNotFallBack_WhenPduModuleConnectedButCllFails()
    {
        var descriptor = new DiagnosticInterfaceDescriptor
        {
            Id = "vas6154",
            DisplayName = "VAS 6154",
            Technology = "VAS 6154",
        };
        var discovery = new FakeDiscoveryService(descriptor);
        var api = new FakePduApi
        {
            CreateCllResult = 0x00000050,
            LastErrorCode = 0x0000000A,
        };

        var manager = new DiagnosticSessionManager(
            discovery,
            @"C:\tools\AudiAI.Bridge32.exe",
            (_, _) => throw new InvalidOperationException("J2534 must not be used for VAS."),
            pduApiFactory: () => api);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => manager.OpenSession("vas6154"));

        Assert.Contains("0x00000050", exception.Message, StringComparison.Ordinal);
        Assert.Contains("PDUGetLastError", exception.Message, StringComparison.Ordinal);
        Assert.True(api.IsDisposed);
    }

    [Fact]
    public async Task Manager_RejectsAmbiguousVasModulesBeforeConnectingOrFallingBack()
    {
        var api = new FakePduApi();
        api.Modules.Add(api.Modules[0] with { HMod = FakePduApi.HMod + 1 });
        using var fallbackListener = new TcpListener(IPAddress.Loopback, 0);
        fallbackListener.Start();
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused", (_, _) => throw new InvalidOperationException(),
            vasHost: "127.0.0.1", vasPort: ((IPEndPoint)fallbackListener.LocalEndpoint).Port, pduApiFactory: () => api);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => manager.OpenSession("vas6154"));

        Assert.Contains("Flera tillgängliga VAS 6154-moduler", error.Message, StringComparison.Ordinal);
        Assert.Equal(new[] { "Construct", "GetModules", "Destruct", "Dispose" }, api.Calls);
        Assert.False(fallbackListener.Pending());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Manager_ReplacesClosedDpuSessionAfterCancellationWithoutTerminalStatus(bool cancelAccepted)
    {
        var firstApi = new FakePduApi
        {
            EmitTimeout = true,
            EmptyEventResult = cancelAccepted ? 0x71u : 0x11u,
            CancelResult = cancelAccepted ? 0u : 0x60u,
        };
        var secondApi = new FakePduApi { NextResponse = [0x41, 0x00, 0x80, 0, 0, 0] };
        var apis = new Queue<FakePduApi>([firstApi, secondApi]);
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused", (_, _) => throw new InvalidOperationException(),
            pduApiFactory: () => apis.Dequeue());
        var first = await manager.OpenSession("vas6154");
        var request = new AudiAI.Core.ObdII.ObdIIRequest(0x01, 0x00);

        Assert.False((await manager.SendObdRequestAsync("vas6154", request, TimeSpan.FromMilliseconds(35))).Success);
        Assert.False(first.IsOpen);
        var second = await manager.OpenSession("vas6154");

        Assert.NotSame(first, second);
        Assert.True(firstApi.IsDisposed);
        Assert.True(second.IsOpen);
        Assert.True((await manager.SendObdRequestAsync("vas6154", request)).Success);
        await manager.CloseSession("vas6154");
        Assert.True(secondApi.IsDisposed);
    }

    [Fact]
    public async Task Manager_ExposesCorrelatedDtcReadsThroughLiveDataService()
    {
        var api = new FakePduApi
        {
            ResponseFactory = request =>
            {
                if (request.Length == 0) return null;
                // request[0] = mode, request[1] = PID (for Mode 01)
                if (request[0] == 0x01 && request.Length >= 2)
                {
                    return request[1] switch
                    {
                        0x00 => [0x41, 0x00, 0x80, 0x10, 0x00, 0x00], // Mode 01 PID 0x00: advertises PID 0x01 (bit 7) and PID 0x0C (bit 3 of byte 1)
                        0x01 => [0x41, 0x01, 0x81, 0x07, 0x65, 0x00], // Mode 01 PID 0x01: MIL on, 1 confirmed DTC
                        _ => null,
                    };
                }
                // DTC reads (Mode 03, 07) have only mode byte
                return request[0] switch
                {
                    0x03 => [0x43, 0x01, 0x03, 0x00],       // Mode 03: count 1, P0300
                    0x07 => [0x47, 0x00],                   // Mode 07: no pending DTCs
                    _ => null,
                };
            },
        };
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused", (_, _) => throw new InvalidOperationException(),
            pduApiFactory: () => api);
        await manager.OpenSession("vas6154");
        try
        {
            var service = new LiveDataService(new SessionObdIIClient(manager));
            var stored = await service.ReadConfirmedDtcsAsync();
            api.NextResponse = [0x47, 0x00];
            var pending = await service.ReadPendingDtcsAsync();

            Assert.True(stored.Status == ReadingStatus.Live, $"stored: {stored.Status} {stored.Message}");
            var fault = Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<DtcRecord>>(stored.Value));
            Assert.True(stored.CorrelatedResponse);
            Assert.Equal("P0300", fault.Code);
            Assert.Equal(DtcStatus.Stored, fault.Status);
            Assert.Equal(ReadingStatus.Live, pending.Status);
            Assert.True(pending.CorrelatedResponse);
            Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<DtcRecord>>(pending.Value));
            // ObdRequestBoundary adds PID 0x00 bitmap discovery before PID 0x01 monitor request
            Assert.Collection(api.Sent,
                bitmapDiscovery => Assert.Equal(new byte[] { 0x01, 0x00 }, bitmapDiscovery),
                monitor => Assert.Equal(new byte[] { 0x01, 0x01 }, monitor),
                storedRequest => Assert.Equal(new byte[] { 0x03 }, storedRequest),
                pendingRequest => Assert.Equal(new byte[] { 0x07 }, pendingRequest));
        }
        finally
        {
            await manager.CloseSession("vas6154");
        }
    }

    [Fact]
    public async Task Manager_ConcurrentVasOpensUseOneNativeSession()
    {
        var discoveryResult = new TaskCompletionSource<IReadOnlyList<DiagnosticInterfaceDescriptor>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var discovery = new Mock<IInterfaceDiscoveryService>();
        discovery.Setup(service => service.DiscoverAsync(It.IsAny<CancellationToken>())).Returns(discoveryResult.Task);
        var api = new FakePduApi();
        var manager = new DiagnosticSessionManager(
            discovery.Object, "unused", (_, _) => throw new InvalidOperationException(), pduApiFactory: () => api);

        var first = manager.OpenSession("vas6154");
        var second = manager.OpenSession("vas6154");
        discoveryResult.SetResult([VasDescriptor()]);
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Same(await first, await second);
        discovery.Verify(service => service.DiscoverAsync(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Single(api.Calls, call => call == "Construct");
        await manager.CloseSession("vas6154");
    }

    [Fact]
    public async Task VasObdQualification_RejectsJ2534BeforeStartingTheBridge()
    {
        var bridgeCalls = 0;
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(new DiagnosticInterfaceDescriptor
            {
                Id = "j2534:Test", DisplayName = "Test", Technology = "J2534"
            }),
            "unused",
            (_, _) => { bridgeCalls++; throw new InvalidOperationException("Unexpected bridge"); },
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW04);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() => manager.OpenSession("j2534:Test"));

        Assert.Contains("VAS", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, bridgeCalls);
        Assert.Null(manager.TryGetOpenSession("j2534:Test"));
    }

    [Fact]
    public async Task J2534ObdQualification_RejectsVasBeforeLoadingPduApi()
    {
        var pduCalls = 0;
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()),
            "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => { pduCalls++; return new FakePduApi(); },
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.J2534,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW10);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() => manager.OpenSession("vas6154"));

        Assert.Contains("J2534", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, pduCalls);
        Assert.Null(manager.TryGetOpenSession("vas6154"));
    }

    [Fact]
    public async Task VasObdQualification_DoesNotFallBackToUsbOrTcpWhenPduCannotOpen()
    {
        var api = new FakePduApi();
        api.Modules.Clear();
        using var fallbackListener = new TcpListener(IPAddress.Loopback, 0);
        fallbackListener.Start();
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor() with { UsbDevicePath = @"\\?\fake-usb" }),
            "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            vasHost: "127.0.0.1",
            vasPort: ((IPEndPoint)fallbackListener.LocalEndpoint).Port,
            pduApiFactory: () => api,
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW04);

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.OpenSession("vas6154"));

        Assert.False(fallbackListener.Pending());
        Assert.True(api.IsDisposed);
        Assert.Null(manager.TryGetOpenSession("vas6154"));
    }

    [Fact]
    public async Task VasObdQualification_UsesOnlyThePduSession()
    {
        var api = new FakePduApi();
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => api,
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW04);

        var session = await manager.OpenSession("vas6154");

        Assert.IsType<Vas6154PduSession>(session);
        Assert.True(session.IsOpen);
        await manager.CloseSession("vas6154");
    }

    [Fact]
    public async Task ObdQualification_BlocksUdsTrafficAtTheSessionBoundary()
    {
        var api = new FakePduApi();
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => api,
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW04);
        await manager.OpenSession("vas6154");

        var result = await manager.SendUdsRequestAsync("vas6154", 0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Empty(api.Sent);
        await manager.CloseSession("vas6154");
    }

    [Fact]
    public async Task VasObdQualification_DirectSessionCall_CannotBypassAuthorization()
    {
        var api = new FakePduApi();
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => api,
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW04);
        var session = await manager.OpenSession("vas6154");
        var vasSession = Assert.IsType<Vas6154PduSession>(session);

        // Update qualification context with actual session ID and default responder (0x7E8 for VAS OBD)
        vasSession.UpdateQualificationContext(ObdQualificationContext.Create(ObdQualificationMode.Vas, session.Id, 0x7E8, ObdQualificationScenario.HW04));

        // Direct call to session.SendObdRequestAsync with unauthorized Mode 04
        var result = await vasSession.SendObdRequestAsync(new ObdIIRequest(0x04, 0x00));

        Assert.False(result.Success);
        Assert.Contains("inte auktoriserat", result.Message);
        Assert.Empty(api.Sent); // Zero native transmission calls
        await manager.CloseSession("vas6154");
    }

    [Fact]
    public async Task VasObdQualification_DirectSessionCall_Mode02Rejected()
    {
        var api = new FakePduApi();
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => api,
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW04);
        var session = await manager.OpenSession("vas6154");
        var vasSession = Assert.IsType<Vas6154PduSession>(session);

        // Update qualification context with actual session ID and default responder (0x7E8 for VAS OBD)
        vasSession.UpdateQualificationContext(ObdQualificationContext.Create(ObdQualificationMode.Vas, session.Id, 0x7E8, ObdQualificationScenario.HW04));

        // Direct call with Mode 02 (freeze frame) - not authorized in OBD-II qualification
        var result = await vasSession.SendObdRequestAsync(new ObdIIRequest(0x02, 0x0C));

        Assert.False(result.Success);
        Assert.Contains("inte auktoriserat", result.Message);
        Assert.Empty(api.Sent);
        await manager.CloseSession("vas6154");
    }

    [Fact]
    public async Task J2534ObdQualification_DirectSessionCall_CannotBypassAuthorization()
    {
        var bridgeCalls = 0;
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(new DiagnosticInterfaceDescriptor
            {
                Id = "j2534:Test", DisplayName = "Test", Technology = "J2534"
            }),
            "unused",
            (_, _) =>
            {
                var (client, _) = CreateBridgeChain();
                bridgeCalls++;
                return client;
            },
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.J2534,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW10);
        var session = await manager.OpenSession("j2534:Test");
        var j2534Session = Assert.IsType<J2534DiagnosticSession>(session);

        // Update qualification context with actual session ID and default responder
        j2534Session.UpdateQualificationContext(ObdQualificationContext.Create(ObdQualificationMode.J2534, session.Id, 0x7E8, ObdQualificationScenario.HW10));

        // Direct call to session.SendObdRequestAsync with unauthorized Mode 04
        var result = await j2534Session.SendObdRequestAsync(new ObdIIRequest(0x04, 0x00));

        Assert.False(result.Success);
        Assert.Contains("inte auktoriserat", result.Message);
        await manager.CloseSession("j2534:Test");
    }

    [Fact]
    public async Task J2534ObdQualification_DirectSessionCall_UdsRejected()
    {
        var bridgeCalls = 0;
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(new DiagnosticInterfaceDescriptor
            {
                Id = "j2534:Test", DisplayName = "Test", Technology = "J2534"
            }),
            "unused",
            (_, _) =>
            {
                var (client, _) = CreateBridgeChain();
                bridgeCalls++;
                return client;
            },
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.J2534,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW10);
        var session = await manager.OpenSession("j2534:Test");
        var j2534Session = Assert.IsType<J2534DiagnosticSession>(session);

        // Direct UDS call during OBD-II qualification
        var result = await j2534Session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Contains("avstängd under kontrollerad OBD-II-kvalificering", result.Message);
        await manager.CloseSession("j2534:Test");
    }

    [Fact]
    public async Task BridgeServer_Qualification_RejectsObdRequestBeforeWriteMsgs()
    {
        var api = new SimulatedPassThru();
        var qualContext = ObdQualificationContext.CreateTransport(
            ObdQualificationMode.J2534,
            ObdQualificationScenario.HW10);
        var server = new BridgeServer(api, TextReader.Null, TextWriter.Null, null, qualContext);

        // Unauthorized Mode 04 request - use correct protocol version (property "v" not "version")
        var requestJson = "{\"id\":1,\"v\":3,\"method\":\"obdRequest\",\"params\":{\"channelId\":1,\"data\":\"0400\"}}";
        var response = server.Handle(requestJson);

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.InvalidRequest, response.Error!.Code);
        Assert.Contains("inte auktoriserat", response.Error.Message);
        Assert.Equal(0, api.WriteCount); // Zero native WriteMsgs calls
    }

    [Fact]
    public async Task BridgeServer_Qualification_RejectsUdsRequestBeforeWriteMsgs()
    {
        var api = new SimulatedPassThru();
        var qualContext = ObdQualificationContext.CreateTransport(
            ObdQualificationMode.J2534,
            ObdQualificationScenario.HW10);
        var server = new BridgeServer(api, TextReader.Null, TextWriter.Null, null, qualContext);

        // UDS request during OBD-II qualification - use correct protocol version (property "v" not "version")
        var requestJson = "{\"id\":2,\"v\":3,\"method\":\"udsRequest\",\"params\":{\"channelId\":1,\"data\":\"22F190\"}}";
        var response = server.Handle(requestJson);

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.InvalidRequest, response.Error!.Code);
        Assert.Contains("avstängd under kontrollerad OBD-II-kvalificering", response.Error.Message);
        Assert.Equal(0, api.WriteCount); // Zero native WriteMsgs calls
    }

    [Fact]
    public async Task Qualification_SessionReplacement_InvalidatesPreviousAuthorization()
    {
        var api = new FakePduApi();
        // Set up valid PID 0x00 bitmap response for the new session (supports PID 0x01)
        api.NextResponse = new byte[] { 0x41, 0x00, 0x80, 0x00, 0x00, 0x00 };
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => api,
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW04);

        // Open first session
        var session1 = await manager.OpenSession("vas6154");
        var sessionId1 = session1.Id;

        // Close and open new session (simulating session replacement)
        await manager.CloseSession("vas6154");
        var session2 = await manager.OpenSession("vas6154");
        var sessionId2 = session2.Id;

        Assert.NotEqual(sessionId1, sessionId2);

        // Update qualification context for new session (default responder 0x7E8)
        var vasSession = Assert.IsType<Vas6154PduSession>(session2);
        vasSession.UpdateQualificationContext(ObdQualificationContext.Create(ObdQualificationMode.Vas, session2.Id, 0x7E8, ObdQualificationScenario.HW04));

        // Should succeed with new session (PID 0x00 is authorized)
        var result = await vasSession.SendObdRequestAsync(new ObdIIRequest(0x01, 0x00));
        Assert.True(result.Success);
        await manager.CloseSession("vas6154");
    }

    [Fact]
    public async Task Qualification_ResponderChange_InvalidatesCachedSupport()
    {
        var api = new FakePduApi();
        // Set up valid PID 0x00 bitmap response (supports PID 0x01 and 0x0C)
        api.NextResponse = new byte[] { 0x41, 0x00, 0x80, 0x10, 0x00, 0x00 }; // Bitmap: PID 0x01 (byte 0 bit 7) and PID 0x0C (byte 1 bit 4)
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => api,
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW07);
        await manager.OpenSession("vas6154");

        // Get the boundary directly from the manager
        var boundaryField = manager.GetType()
            .GetField("_obdBoundaries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var boundary = boundaryField.GetValue(manager) as System.Collections.Concurrent.ConcurrentDictionary<string, ObdRequestBoundary>;

        Assert.NotNull(boundary);
        Assert.True(boundary!.TryGetValue("vas6154", out var obdBoundary));
        Assert.NotNull(obdBoundary);

        // Get the session and update session qualification context via reflection
        // (ObdRequestBoundary no longer handles qualification enforcement; it's done at transport boundaries)
        var session = manager.TryGetOpenSession("vas6154")!;
        var qualContext = ObdQualificationContext.Create(
            ObdQualificationMode.Vas,
            session.Id,
            0x7E8,
            ObdQualificationScenario.HW07);

        // Update session's qualification context via reflection (internal method)
        var sessionType = session.GetType();
        var updateMethod = sessionType.GetMethod("UpdateQualificationContext", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.NotNull(updateMethod);
        updateMethod.Invoke(session, [qualContext]);

        // First request succeeds (PID 0x00 bitmap discovery)
        api.NextResponse = new byte[] { 0x41, 0x00, 0x80, 0x10, 0x00, 0x00 };
        var result1 = await obdBoundary.SendRequestAsync(new ObdIIRequest(0x01, 0x00));
        Assert.NotNull(result1.Response);
        Assert.True(result1.Success);

        // Now request an individual PID (0x0C) - should succeed with original responder
        api.NextResponse = new byte[] { 0x41, 0x0C, 0x0B, 0x2B }; // PID 0x0C response
        var resultPid = await obdBoundary.SendRequestAsync(new ObdIIRequest(0x01, 0x0C));
        Assert.True(resultPid.Success);

        // Simulate responder change by updating qualification context to different responder.
        // Cached PID support belongs to the old responder and must not authorize the new one.
        var sentBeforeResponderChange = api.Sent.Count;
        var newQualContext = ObdQualificationContext.Create(
            ObdQualificationMode.Vas,
            session.Id,
            0x7E9,
            ObdQualificationScenario.HW07);
        updateMethod.Invoke(session, [newQualContext]);

        // Request individual PID with new responder context should fail (responder validation at transport boundary)
        api.NextResponse = new byte[] { 0x41, 0x0C, 0x0B, 0x2B };
        var result2 = await obdBoundary.SendRequestAsync(new ObdIIRequest(0x01, 0x0C));

        Assert.False(result2.Success);
        Assert.Contains("matchar inte aktiv svarare", result2.Message);
        Assert.Equal(sentBeforeResponderChange, api.Sent.Count); // Zero native calls after responder mismatch
        await manager.CloseSession("vas6154");
    }

    [Fact]
    public async Task Qualification_MissingContext_FailsClosed()
    {
        var api = new FakePduApi();
        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(VasDescriptor()), "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => api,
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas,
            obdScenario: AudiAI.Core.ObdII.ObdQualificationScenario.HW04);
        await manager.OpenSession("vas6154");

        // Get the session (transport boundary) directly
        var session = manager.TryGetOpenSession("vas6154")!;
        var vasSession = session as Vas6154PduSession;
        Assert.NotNull(vasSession);

        // Invalidate qualification context at transport boundary
        vasSession!.UpdateQualificationContext(ObdQualificationContext.Invalidated);

        // Send request through boundary (which forwards to transport boundary)
        var boundaryField = manager.GetType()
            .GetField("_obdBoundaries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var boundary = boundaryField.GetValue(manager) as System.Collections.Concurrent.ConcurrentDictionary<string, ObdRequestBoundary>;
        Assert.NotNull(boundary);
        Assert.True(boundary!.TryGetValue("vas6154", out var obdBoundary));
        Assert.NotNull(obdBoundary);

        var result = await obdBoundary.SendRequestAsync(new ObdIIRequest(0x01, 0x00));

        Assert.False(result.Success);
        Assert.Contains("ogiltig (invaliderad)", result.Message);
        await manager.CloseSession("vas6154");
    }

    [Fact]
    public async Task ObdQualification_HW04_RejectsDtcAndVinBeforeNativeTransmission()
    {
        var api = new FakePduApi();
        var manager = CreateQualifyingVasManager(api, ObdQualificationScenario.HW04);
        var session = await manager.OpenSession("vas6154");
        var vasSession = Assert.IsType<Vas6154PduSession>(session);
        try
        {
            var dtc = await vasSession.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs));
            var vin = await vasSession.SendObdRequestAsync(
                new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02));

            Assert.False(dtc.Success);
            Assert.Contains("inte auktoriserat", dtc.Message);
            Assert.False(vin.Success);
            Assert.Contains("inte auktoriserat", vin.Message);
            Assert.Empty(api.Sent);
        }
        finally
        {
            await manager.CloseSession("vas6154");
        }
    }

    [Fact]
    public async Task ObdQualification_HW04_RejectsIndividualPidsEvenWithAdvertisedSupport()
    {
        // HW04 only allows bitmap blocks (0x00, 0x20..0xE0).
        // Even if the bitmap advertises support for 0x0C and 0x42,
        // the individual PID requests must be rejected at the authorization boundary.
        var api = new FakePduApi
        {
            ResponseFactory = request => request switch
            {
                // Bitmap 0x00: advertises support for 0x0C (engine RPM) and 0x42 (control module voltage)
                [0x01, 0x00] => [0x41, 0x00, 0x00, 0x08, 0x00, 0x00], // bits for 0x04, 0x0C, 0x40
                // Bitmap 0x20: no additional support
                [0x01, 0x20] => [0x41, 0x20, 0x00, 0x00, 0x00, 0x00],
                // Bitmap 0x40: no additional support
                [0x01, 0x40] => [0x41, 0x40, 0x00, 0x00, 0x00, 0x00],
                // Individual PID 0x0C (RPM) - should be REJECTED by authorization before transmission
                [0x01, 0x0C] => [0x41, 0x0C, 0x0B, 0x2B],
                // Individual PID 0x42 (Control Module Voltage) - should be REJECTED
                [0x01, 0x42] => [0x41, 0x42, 0x3A, 0x98],
                _ => null
            }
        };
        var manager = CreateQualifyingVasManager(api, ObdQualificationScenario.HW04);
        var session = await manager.OpenSession("vas6154");
        var vasSession = Assert.IsType<Vas6154PduSession>(session);
        try
        {
            // Bitmap discovery should work
            var bitmap00 = await vasSession.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00));
            var bitmap20 = await vasSession.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x20));
            var bitmap40 = await vasSession.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x40));

            Assert.True(bitmap00.Success, bitmap00.Message);
            Assert.True(bitmap20.Success, bitmap20.Message);
            Assert.True(bitmap40.Success, bitmap40.Message);

            // Individual PID 0x0C (RPM) - authorized bitmap but NOT authorized PID for HW04
            var rpm = await vasSession.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C));
            Assert.False(rpm.Success);
            Assert.Contains("inte auktoriserat", rpm.Message);

            // Individual PID 0x42 (Control Module Voltage) - authorized bitmap but NOT authorized PID for HW04
            var voltage = await vasSession.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x42));
            Assert.False(voltage.Success);
            Assert.Contains("inte auktoriserat", voltage.Message);

            // No native transmission should have occurred for the rejected requests
            // Only the 3 bitmap requests should have been sent
            Assert.Equal(3, api.Sent.Count);
            Assert.Contains(api.Sent, r => r.SequenceEqual(new byte[] { 0x01, 0x00 }));
            Assert.Contains(api.Sent, r => r.SequenceEqual(new byte[] { 0x01, 0x20 }));
            Assert.Contains(api.Sent, r => r.SequenceEqual(new byte[] { 0x01, 0x40 }));
        }
        finally
        {
            await manager.CloseSession("vas6154");
        }
    }

    [Fact]
    public async Task ObdQualification_HW10_RejectsIndividualPidsEvenWithAdvertisedSupport()
    {
        // HW10 (J2534) only allows bitmap blocks (0x00, 0x20..0xE0).
        // Even if the bitmap advertises support for 0x0C and 0x42,
        // the individual PID requests must be rejected at the authorization boundary.
        var (manager, bridgeTask, simulator) = CreateQualifyingJ2534Manager(ObdQualificationScenario.HW10);
        var session = await manager.OpenSession("j2534:Test");
        var j2534Session = Assert.IsType<J2534DiagnosticSession>(session);
        try
        {
            // Bitmap discovery should work
            var bitmap00 = await j2534Session.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00));
            var bitmap20 = await j2534Session.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x20));
            var bitmap40 = await j2534Session.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x40));

            Assert.True(bitmap00.Success, bitmap00.Message);
            Assert.True(bitmap20.Success, bitmap20.Message);
            Assert.True(bitmap40.Success, bitmap40.Message);

            // Individual PID 0x0C (RPM) - authorized bitmap but NOT authorized PID for HW10
            var rpm = await j2534Session.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C));
            Assert.False(rpm.Success);
            Assert.Contains("inte auktoriserat", rpm.Message);

            // Individual PID 0x42 (Control Module Voltage) - authorized bitmap but NOT authorized PID for HW10
            var voltage = await j2534Session.SendObdRequestAsync(new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x42));
            Assert.False(voltage.Success);
            Assert.Contains("inte auktoriserat", voltage.Message);

            // No native transmission should have occurred for the rejected requests
            // Only the 3 bitmap requests should have been sent to the simulator
            Assert.Equal(3, simulator.WriteCount);
        }
        finally
        {
            await manager.CloseSession("j2534:Test");
            await bridgeTask;
        }
    }

    private static (DiagnosticSessionManager Manager, Task BridgeServerTask, SimulatedPassThru Simulator) CreateQualifyingJ2534Manager(
        ObdQualificationScenario scenario)
    {
        var simulator = new SimulatedPassThru();
        var toServer = new Pipe();
        var toClient = new Pipe();

        var server = new BridgeServer(
            simulator,
            new StreamReader(toServer.Reader.AsStream(), Encoding.UTF8),
            new StreamWriter(toClient.Writer.AsStream(), new UTF8Encoding(false)) { AutoFlush = true });

        var serverTask = server.RunAsync();

        var client = new BridgeClient(
            toClient.Reader.AsStream(),
            toServer.Writer.AsStream(),
            TimeSpan.FromSeconds(5));

        var manager = new DiagnosticSessionManager(
            new FakeDiscoveryService(new DiagnosticInterfaceDescriptor
            {
                Id = "j2534:Test",
                DisplayName = "Test",
                Technology = "J2534"
            }),
            @"C:\tools\AudiAI.Bridge32.exe",
            (_, _) => client,
            obdQualification: ObdQualificationMode.J2534,
            obdScenario: scenario);
        return (manager, serverTask, simulator);
    }

    [Fact]
    public async Task ObdQualification_HW05_AllowsCoolantPidAndRejectsUnrelatedPidBeforeTransmission()
    {
        var api = new FakePduApi
        {
            ResponseFactory = request => request is [0x01, 0x05] ? [0x41, 0x05, 0x5A] : null
        };
        var manager = CreateQualifyingVasManager(api, ObdQualificationScenario.HW05);
        var session = await manager.OpenSession("vas6154");
        var vasSession = Assert.IsType<Vas6154PduSession>(session);
        try
        {
            var rejected = await vasSession.SendObdRequestAsync(
                new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C));

            Assert.False(rejected.Success);
            Assert.Contains("inte auktoriserat", rejected.Message);
            Assert.Empty(api.Sent);

            var allowed = await vasSession.SendObdRequestAsync(
                new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x05));

            Assert.True(allowed.Success, allowed.Message);
            Assert.Equal([new byte[] { 0x01, 0x05 }], api.Sent);
        }
        finally
        {
            await manager.CloseSession("vas6154");
        }
    }

    [Fact]
    public async Task ObdQualification_HW08_PermitsMode03WithRequiredPrerequisites()
    {
        var api = new FakePduApi
        {
            ResponseFactory = request => request switch
            {
                [0x01, 0x00] => [0x41, 0x00, 0x80, 0x00, 0x00, 0x00],
                [0x01, 0x01] => [0x41, 0x01, 0x81, 0x07, 0x65, 0x00],
                [0x03] => [0x43, 0x01, 0x03, 0x00],
                _ => null
            }
        };
        var manager = CreateQualifyingVasManager(api, ObdQualificationScenario.HW08);
        await manager.OpenSession("vas6154");
        try
        {
            var service = new LiveDataService(new SessionObdIIClient(manager));
            var result = await service.ReadConfirmedDtcsAsync();

            Assert.Equal(ReadingStatus.Live, result.Status);
            var fault = Assert.Single(
                Assert.IsAssignableFrom<IReadOnlyList<DtcRecord>>(result.Value));
            Assert.Equal("P0300", fault.Code);
            Assert.Equal(
                [new byte[] { 0x01, 0x00 }, new byte[] { 0x01, 0x01 }, new byte[] { 0x03 }],
                api.Sent);
        }
        finally
        {
            await manager.CloseSession("vas6154");
        }
    }

    [Fact]
    public async Task ObdQualification_HW09_DoesNotRequestVinWithoutAdvertisedSupport()
    {
        var api = new FakePduApi
        {
            ResponseFactory = request => request is [0x09, 0x00]
                ? [0x49, 0x00, 0x00, 0x00, 0x00, 0x00]
                : null
        };
        var manager = CreateQualifyingVasManager(api, ObdQualificationScenario.HW09);
        var session = await manager.OpenSession("vas6154");
        var vasSession = Assert.IsType<Vas6154PduSession>(session);
        try
        {
            var mode01 = await vasSession.SendObdRequestAsync(
                new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00));
            Assert.False(mode01.Success);
            Assert.Contains("inte auktoriserat", mode01.Message);
            Assert.Empty(api.Sent);

            var service = new LiveDataService(new SessionObdIIClient(manager));
            var result = await service.ReadVinAsync();

            Assert.NotEqual(ReadingStatus.Live, result.Status);
            Assert.Equal([new byte[] { 0x09, 0x00 }], api.Sent);
        }
        finally
        {
            await manager.CloseSession("vas6154");
        }
    }

    [Fact]
    public async Task ObdQualification_HW09_ReadsVinAfterVerifiedSupportDiscovery()
    {
        var api = new FakePduApi
        {
            ResponseFactory = request => request switch
            {
                [0x09, 0x00] => [0x49, 0x00, 0x40, 0x00, 0x00, 0x00],
                [0x09, 0x02] => [0x49, 0x02, 0x01, .. Encoding.ASCII.GetBytes("WAUZZZ8P37A123456")],
                _ => null
            }
        };
        var manager = CreateQualifyingVasManager(api, ObdQualificationScenario.HW09);
        await manager.OpenSession("vas6154");
        try
        {
            var service = new LiveDataService(new SessionObdIIClient(manager));
            var result = await service.ReadVinAsync();

            Assert.Equal(ReadingStatus.Live, result.Status);
            Assert.Equal("WAUZZZ8P37A123456", result.Value);
            Assert.Equal([new byte[] { 0x09, 0x00 }, new byte[] { 0x09, 0x02 }], api.Sent);
        }
        finally
        {
            await manager.CloseSession("vas6154");
        }
    }

    [Theory]
    [InlineData("0101")]
    [InlineData("0300")]
    [InlineData("0902")]
    public async Task BridgeServer_Qualification_HW11_RejectsUnauthorizedRequestBeforeNativeCall(string data)
    {
        var api = new Mock<IPassThruApi>(MockBehavior.Strict);
        var qualContext = ObdQualificationContext.CreateTransport(
            ObdQualificationMode.J2534,
            ObdQualificationScenario.HW11);
        var server = new BridgeServer(api.Object, TextReader.Null, TextWriter.Null, null, qualContext);

        var requestJson = $"{{\"id\":1,\"v\":3,\"method\":\"obdRequest\",\"params\":{{\"channelId\":1,\"data\":\"{data}\"}}}}";
        var response = server.Handle(requestJson);

        Assert.False(response.Ok);
        Assert.Equal(BridgeErrorCodes.InvalidRequest, response.Error!.Code);
        Assert.Contains("inte auktoriserat", response.Error.Message);
        api.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("0100")]
    [InlineData("0120")]
    [InlineData("0140")]
    [InlineData("0105")]
    [InlineData("010C")]
    [InlineData("0142")]
    public void BridgeServer_Qualification_HW11_ForwardsOnlyScenarioAuthorizedRequests(string data)
    {
        var api = new Mock<IPassThruApi>();
        var qualContext = ObdQualificationContext.CreateTransport(
            ObdQualificationMode.J2534,
            ObdQualificationScenario.HW11);
        var server = new BridgeServer(api.Object, TextReader.Null, TextWriter.Null, null, qualContext);
        var requestJson = $"{{\"id\":2,\"v\":3,\"method\":\"obdRequest\",\"params\":{{\"channelId\":1,\"data\":\"{data}\"}}}}";

        var response = server.Handle(requestJson);

        Assert.True(response.Ok);
        var expected = Convert.FromHexString(data);
        api.Verify(
            driver => driver.WriteMsgs(1, It.Is<byte[]>(payload => payload.SequenceEqual(expected))),
            Times.Once);
    }

    [Theory]
    [InlineData(ObdQualificationMode.Vas, ObdQualificationScenario.None)]
    [InlineData(ObdQualificationMode.Vas, ObdQualificationScenario.HW10)]
    [InlineData(ObdQualificationMode.J2534, ObdQualificationScenario.HW04)]
    [InlineData(ObdQualificationMode.J2534, ObdQualificationScenario.None)]
    [InlineData(ObdQualificationMode.None, ObdQualificationScenario.HW04)]
    [InlineData(ObdQualificationMode.None, ObdQualificationScenario.HW11)]
    public void QualificationContext_MissingOrMismatchedScenario_FailsClosed(
        ObdQualificationMode mode,
        ObdQualificationScenario scenario)
    {
        var sessionId = Guid.NewGuid();
        var context = ObdQualificationContext.Create(mode, sessionId, 0x7E8, scenario);

        var result = context.ValidateTransportBoundary(
            new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00), sessionId, 0x7E8);

        Assert.NotNull(result);
        Assert.False(result!.Success);
        Assert.Contains("saknar giltig scenarieidentifierare", result.Message);
        Assert.NotNull(context.ValidateScenarioAuthorization(
            new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)));
    }

    [Fact]
    public void ObdQualification_None_KeepsNormalServiceAccess()
    {
        var authorization = ObdScenarioAuthorization.For(ObdQualificationScenario.HW10);
        Assert.True(authorization.IsModeAuthorized(ObdIIMode.ShowCurrentData));
        Assert.False(authorization.IsModeAuthorized(ObdIIMode.ShowConfirmedDTCs));
        Assert.True(ObdQualificationContext.None.ValidateTransportBoundary(
            new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs), Guid.Empty, 0) is null);
        Assert.True(ObdQualificationContext.None.ValidateScenarioAuthorization(
            new ObdIIRequest(ObdIIMode.ShowPendingDTCs)) is null);
    }

    private static DiagnosticSessionManager CreateQualifyingVasManager(
        FakePduApi api,
        ObdQualificationScenario scenario) =>
        new(
            new FakeDiscoveryService(VasDescriptor()),
            "unused",
            (_, _) => throw new InvalidOperationException("Unexpected bridge"),
            pduApiFactory: () => api,
            obdQualification: ObdQualificationMode.Vas,
            obdScenario: scenario);

    private static DiagnosticInterfaceDescriptor VasDescriptor() => new()
    {
        Id = "vas6154",
        DisplayName = "VAS 6154",
        Technology = "VAS 6154",
    };

    private static (BridgeClient Client, Task ServerTask) CreateBridgeChain()
    {
        var toServer = new Pipe();
        var toClient = new Pipe();

        var server = new BridgeServer(
            new SimulatedPassThru(),
            new StreamReader(toServer.Reader.AsStream(), Encoding.UTF8),
            new StreamWriter(toClient.Writer.AsStream(), new UTF8Encoding(false)) { AutoFlush = true });

        var serverTask = server.RunAsync();

        var client = new BridgeClient(
            toClient.Reader.AsStream(),
            toServer.Writer.AsStream(),
            TimeSpan.FromSeconds(5));

        return (client, serverTask);
    }
}
