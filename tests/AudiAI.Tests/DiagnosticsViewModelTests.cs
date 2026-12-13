using System.Text;
using System.Threading;
using AudiAI.App.ViewModels;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests;

public sealed class DiagnosticsViewModelTests
{
    private const string Vin = "WAUZZZ8P37A123456";

    private static byte[] VinResponse() =>
        [0x62, 0xF1, 0x90, .. Encoding.ASCII.GetBytes(Vin)];

    private static (DiagnosticsViewModel ViewModel, FakeSessionManager Sessions) Create(
        Func<int, byte[], Task<UdsResult>>? responder = null)
    {
        var sessions = new FakeSessionManager
        {
            Responder = responder ?? ((_, _) => Task.FromResult(UdsResult.Ok(VinResponse())))
        };
        return (new DiagnosticsViewModel(new UdsService(sessions)), sessions);
    }

    [Fact]
    public async Task WithoutSession_IsLockedAndAsksUserToConnect()
    {
        var (viewModel, sessions) = Create();
        sessions.SessionOpen = false;

        await viewModel.RefreshStateAsync();
        await viewModel.ReadUdsVinCommand.ExecuteAsync(null);

        Assert.False(viewModel.CanRead);
        Assert.Equal("–", viewModel.VinText);
        Assert.Contains("Frånkopplad", viewModel.StatusText, StringComparison.Ordinal);
        Assert.Empty(sessions.Sent);
        Assert.Empty(viewModel.Dtcs);
    }

    [Fact]
    public async Task OpenSession_EnablesReads()
    {
        var (viewModel, _) = Create();

        await viewModel.RefreshStateAsync();

        Assert.True(viewModel.CanRead);
        Assert.Contains("Ansluten", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadVin_ShowsVinFromEngineEcu()
    {
        var (viewModel, sessions) = Create();
        await viewModel.RefreshStateAsync();

        await viewModel.ReadUdsVinCommand.ExecuteAsync(null);

        Assert.Equal(Vin, viewModel.VinText);
        Assert.Single(sessions.Sent);
        Assert.Equal(0x7E0, sessions.SentCanIds[0]);
    }

    [Fact]
    public async Task ReadVin_UsesSelectedEcu()
    {
        var (viewModel, sessions) = Create();
        await viewModel.RefreshStateAsync();
        viewModel.SelectedEcu = viewModel.Ecus.First(ecu => ecu.CanId == 0x7E1);

        await viewModel.ReadUdsVinCommand.ExecuteAsync(null);

        Assert.Equal(Vin, viewModel.VinText);
        Assert.Equal(0x7E1, Assert.Single(sessions.SentCanIds));
    }

    [Fact]
    public async Task NegativeResponse_ShowsUnsupportedWithNrc()
    {
        var (viewModel, _) = Create((_, _) => Task.FromResult(
            UdsResult.Negative([0x7F, 0x22, 0x31], "negativt svar")));
        await viewModel.RefreshStateAsync();

        await viewModel.ReadUdsVinCommand.ExecuteAsync(null);

        Assert.Equal("Stöds ej", viewModel.VinText);
        Assert.Contains("requestOutOfRange", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadDtcs_FillsList()
    {
        var (viewModel, _) = Create((_, _) => Task.FromResult(UdsResult.Ok(
            [0x59, 0x02, 0xFF, 0x03, 0x00, 0x00, 0x18, 0x01, 0x23, 0x55, 0x04])));
        await viewModel.RefreshStateAsync();

        await viewModel.ReadUdsDtcsCommand.ExecuteAsync(null);

        Assert.Equal(2, viewModel.Dtcs.Count);
        Assert.Equal("0x030000", viewModel.Dtcs[0].Code);
        Assert.Contains("2 felkod", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoDtcs_ReportsZero()
    {
        var (viewModel, _) = Create((_, _) => Task.FromResult(UdsResult.Ok([0x59, 0x02, 0xFF])));
        await viewModel.RefreshStateAsync();

        await viewModel.ReadUdsDtcsCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.Dtcs);
        Assert.Contains("Inga felkoder", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void Ecus_DefaultToEngineFirst()
    {
        var (viewModel, _) = Create();

        Assert.NotEmpty(viewModel.Ecus);
        Assert.NotNull(viewModel.SelectedEcu);
        Assert.Equal(0x7E0, viewModel.SelectedEcu!.CanId);
    }

    private sealed class FakeSessionManager : IDiagnosticSessionManager
    {
        public bool SessionOpen { get; set; } = true;

        public Func<int, byte[], Task<UdsResult>> Responder { get; set; } =
            (_, _) => Task.FromResult(UdsResult.Failed("not configured"));

        public List<byte[]> Sent { get; } = [];

        public List<int> SentCanIds { get; } = [];

        public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces(
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DiagnosticInterfaceDescriptor>>(
                SessionOpen ? [Descriptor()] : []);

        public Task<IDiagnosticSession> OpenSession(string interfaceId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IDiagnosticSession> OpenUsbSessionAsync(string interfaceId, string usbDevicePath, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task CloseSession(string interfaceId, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<bool> TryGetSessionIsOpen(string interfaceId, CancellationToken ct = default) =>
            Task.FromResult(SessionOpen);

        public Task<ObdIIResult> SendObdRequestAsync(
            string interfaceId,
            ObdIIRequest request,
            TimeSpan? timeout = null,
            CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<UdsResult> SendUdsRequestAsync(
            string interfaceId,
            int canId,
            byte[] payload,
            TimeSpan? timeout = null,
            CancellationToken ct = default)
        {
            Sent.Add([.. payload]);
            SentCanIds.Add(canId);
            return Responder(canId, payload);
        }

        public Task<int?> TryReadBatteryMillivoltsAsync(string interfaceId, CancellationToken ct = default) =>
            Task.FromResult<int?>(null);

        private static DiagnosticInterfaceDescriptor Descriptor() => new()
        {
            Id = "j2534:test",
            DisplayName = "Test J2534",
            Technology = "J2534",
            Availability = InterfaceAvailability.DriverReady
        };
    }
}
