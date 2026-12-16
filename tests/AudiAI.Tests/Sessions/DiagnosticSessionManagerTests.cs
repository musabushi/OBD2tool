using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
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
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas);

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
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.J2534);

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
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas);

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
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas);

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
            obdQualification: AudiAI.Core.ObdII.ObdQualificationMode.Vas);
        await manager.OpenSession("vas6154");

        var result = await manager.SendUdsRequestAsync("vas6154", 0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Empty(api.Sent);
        await manager.CloseSession("vas6154");
    }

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
