using AudiAI.App;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AudiAI.Tests;

public sealed class InterfacesSessionTests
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

    }

    private sealed class StubSession : IDiagnosticSession
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string InterfaceName => "Test";
        public bool IsOpen { get; private set; }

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

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
