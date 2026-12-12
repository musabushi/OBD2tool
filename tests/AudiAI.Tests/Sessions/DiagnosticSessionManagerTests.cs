using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Models;
using AudiAI.Tests.Pdu;
using Xunit;

namespace AudiAI.Tests.Sessions;

public sealed class DiagnosticSessionManagerTests
{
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
