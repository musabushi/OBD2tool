using System.Text;
using System.Threading;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.Uds;

public sealed class UdsServiceTests
{
    private const string Vin = "WAUZZZ8P37A123456";

    private static byte[] VinResponse() =>
        [0x62, 0xF1, 0x90, .. Encoding.ASCII.GetBytes(Vin)];

    private static FakeSessionManager Manager(
        Func<int, byte[], Task<UdsResult>> responder) =>
        new() { Responder = responder };

    private static Task<UdsResult> Always(UdsResult result) => Task.FromResult(result);

    [Fact]
    public async Task NoSession_ReturnsDisconnected_WithoutTraffic()
    {
        var sessions = Manager((_, _) => Always(UdsResult.Ok(VinResponse())));
        sessions.SessionOpen = false;
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.ReadVinUdsAsync();

        Assert.False(service.IsOpen);
        Assert.Equal(ReadingStatus.Disconnected, result.Status);
        Assert.Empty(sessions.Sent);
    }

    [Fact]
    public async Task ReadVin_ReturnsTrimmedVin()
    {
        var sessions = Manager((_, _) => Always(UdsResult.Ok(VinResponse())));
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.ReadVinUdsAsync();

        Assert.Equal(ReadingStatus.Live, result.Status);
        Assert.Equal(Vin, result.Value);
        Assert.Equal([0x22, 0xF1, 0x90], Assert.Single(sessions.Sent));
        Assert.Equal(0x7E0, sessions.SentCanIds[0]);
    }

    [Fact]
    public async Task ReadVin_UsesSelectedEcuCanId()
    {
        var sessions = Manager((_, _) => Always(UdsResult.Ok(VinResponse())));
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.ReadVinUdsAsync(canId: 0x7E1);

        Assert.Equal(ReadingStatus.Live, result.Status);
        Assert.Equal(0x7E1, Assert.Single(sessions.SentCanIds));
    }

    [Fact]
    public async Task NegativeResponse_ReturnsUnsupported_WithNrc()
    {
        var sessions = Manager((_, _) => Always(
            UdsResult.Negative([0x7F, 0x22, 0x31], "negativt svar")));
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.ReadVinUdsAsync();

        Assert.Equal(ReadingStatus.Unsupported, result.Status);
        Assert.Contains("requestOutOfRange", result.Message, StringComparison.Ordinal);
        Assert.Contains("NRC 0x31", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Timeout_ReturnsError()
    {
        var sessions = Manager((_, _) => Always(UdsResult.Failed("Ingen svar från ECU inom tidsgränsen.")));
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.ReadVinUdsAsync();

        Assert.Equal(ReadingStatus.Error, result.Status);
        Assert.Contains("tidsgränsen", result.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(new byte[] { 0x10, 0x03 })]
    [InlineData(new byte[] { 0x14, 0xFF, 0xFF, 0xFF })]
    [InlineData(new byte[] { 0x27, 0x01 })]
    [InlineData(new byte[] { 0x2E, 0xF1, 0x90, 0x01 })]
    [InlineData(new byte[] { 0x31, 0x01, 0x02, 0x03 })]
    public async Task WriteService_IsRefusedLocally(byte[] payload)
    {
        var sessions = Manager((_, _) => Always(UdsResult.Ok(VinResponse())));
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.SendReadOnlyAsync(0x7E0, payload);

        Assert.False(result.Success);
        Assert.Contains("Endast läsning", result.Message, StringComparison.Ordinal);
        Assert.Empty(sessions.Sent);
    }

    [Fact]
    public async Task ReadDtcs_ParsesStoredAndPending()
    {
        var sessions = Manager((_, _) => Always(UdsResult.Ok(
            [0x59, 0x02, 0xFF, 0x03, 0x00, 0x00, 0x18, 0x01, 0x23, 0x55, 0x04])));
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.ReadDtcsUdsAsync();

        Assert.Equal(ReadingStatus.Live, result.Status);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value!.Count);
        Assert.Equal("0x030000", result.Value[0].Code);
        Assert.Equal(DtcStatus.Stored, result.Value[0].Status);
        Assert.Equal("0x012355", result.Value[1].Code);
        Assert.Equal(DtcStatus.Pending, result.Value[1].Status);
    }

    [Fact]
    public async Task ReadDtcs_OnNegativeResponse_IsUnsupported()
    {
        var sessions = Manager((_, _) => Always(
            UdsResult.Negative([0x7F, 0x19, 0x11], "negativt svar")));
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.ReadDtcsUdsAsync();

        Assert.Equal(ReadingStatus.Unsupported, result.Status);
        Assert.Contains("serviceNotSupported", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task VasResponse_IsUnsupported_WithExplicitMessage()
    {
        const string vas = "UDS över VAS 6154 stöds ännu inte – använd J2534-kabeln.";
        var sessions = Manager((_, _) => Always(UdsResult.Failed(vas)));
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.ReadVinUdsAsync();

        Assert.Equal(ReadingStatus.Unsupported, result.Status);
        Assert.Equal(vas, result.Message);
    }

    [Fact]
    public async Task NeverRunsParallel()
    {
        var sessions = Manager(async (_, _) =>
        {
            await Task.Delay(25);
            return UdsResult.Ok(VinResponse());
        });
        var service = new UdsService(sessions);
        await service.AttachAsync();

        var reads = Enumerable.Range(0, 5).Select(_ => service.ReadVinUdsAsync()).ToArray();
        await Task.WhenAll(reads);

        Assert.All(reads, read => Assert.Equal(ReadingStatus.Live, read.Result.Status));
        Assert.Equal(1, sessions.PeakConcurrent);
        Assert.Equal(5, sessions.Sent.Count);
    }

    [Fact]
    public async Task DetachedService_DoesNotSendAfterAttachWithoutSession()
    {
        var sessions = Manager((_, _) => Always(UdsResult.Ok(VinResponse())));
        sessions.SessionOpen = false;
        var service = new UdsService(sessions);

        await service.AttachAsync();
        var result = await service.ReadDtcsUdsAsync();

        Assert.Equal(ReadingStatus.Disconnected, result.Status);
        Assert.Empty(sessions.Sent);
    }

    private sealed class FakeSessionManager : IDiagnosticSessionManager
    {
        private int _active;
        private int _peak;

        public bool SessionOpen { get; set; } = true;

        public Func<int, byte[], Task<UdsResult>> Responder { get; set; } =
            (_, _) => Task.FromResult(UdsResult.Failed("not configured"));

        public List<byte[]> Sent { get; } = [];

        public List<int> SentCanIds { get; } = [];

        public int PeakConcurrent => _peak;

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

        public Task<int?> TryReadBatteryMillivoltsAsync(string interfaceId, CancellationToken ct = default) =>
            Task.FromResult<int?>(null);

        public async Task<UdsResult> SendUdsRequestAsync(
            string interfaceId,
            int canId,
            byte[] payload,
            TimeSpan? timeout = null,
            CancellationToken ct = default)
        {
            Sent.Add([.. payload]);
            SentCanIds.Add(canId);

            var active = Interlocked.Increment(ref _active);
            try
            {
                var peak = Volatile.Read(ref _peak);
                while (active > peak)
                {
                    var seen = Interlocked.CompareExchange(ref _peak, active, peak);
                    if (seen == peak)
                    {
                        break;
                    }

                    peak = seen;
                }

                return await Responder(canId, payload).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }

        private static DiagnosticInterfaceDescriptor Descriptor() => new()
        {
            Id = "j2534:test",
            DisplayName = "Test J2534",
            Technology = "J2534",
            Availability = InterfaceAvailability.DriverReady
        };
    }
}
