using System.Text;
using System.Threading;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Core.Uds;
using AudiAI.Vehicle;
using Moq;
using Xunit;

namespace AudiAI.Tests.Uds;

public sealed class AutoScanServiceTests
{
    private const string TestVin = "WAUZZZ8P37A123456";

    private static byte[] VinResponse(string vin) =>
        [0x62, 0xF1, 0x90, .. Encoding.ASCII.GetBytes(vin)];

    private static byte[] DtcResponse(params (string Code, DtcStatus Status)[] dtcs)
    {
        var bytes = new List<byte> { 0x59, 0x02, 0xFF };
        foreach (var (code, status) in dtcs)
        {
            var high = (byte)(code[1] - '0');
            var low = (byte)(code[2] - '0');
            bytes.Add(high);
            bytes.Add(low);
            bytes.Add(status switch
            {
                DtcStatus.Stored => 0x08,
                DtcStatus.Pending => 0x10,
                _ => 0x00
            });
        }
        return [.. bytes];
    }

    private sealed class FakeUdsService : UdsService
    {
        private readonly Dictionary<int, (ReadResult<string> Vin, ReadResult<IReadOnlyList<DtcRecord>> Dtcs)> _stubs = new();

        public Dictionary<int, (ReadResult<string>, ReadResult<IReadOnlyList<DtcRecord>>)> Stubs => _stubs;

        public FakeUdsService() : base(new Mock<IDiagnosticSessionManager>().Object) { }

        public void Stub(int canId, ReadResult<string> vin, ReadResult<IReadOnlyList<DtcRecord>> dtcs)
            => _stubs[canId] = (vin, dtcs);

        public override async Task<ReadResult<string>> ReadVinUdsAsync(int canId = EngineCanId, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            if (_stubs.TryGetValue(canId, out var stub))
            {
                return stub.Vin;
            }
            return ReadResult<string>.Error("not configured");
        }

        public override async Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadDtcsUdsAsync(byte mask = 0xFF, int canId = EngineCanId, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            if (_stubs.TryGetValue(canId, out var stub))
            {
                return stub.Dtcs;
            }
            return ReadResult<IReadOnlyList<DtcRecord>>.Error("not configured");
        }
    }

    private sealed class FakeSessionManager : IDiagnosticSessionManager
    {
        public bool SessionOpen { get; set; } = true;
        public Func<Task<bool>>? SessionOpenProvider { get; set; }

        public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DiagnosticInterfaceDescriptor>>(
                SessionOpen ? [new DiagnosticInterfaceDescriptor { Id = "vas6154", DisplayName = "VAS 6154", Technology = "VAS 6154" }] : []);

        public Task<IDiagnosticSession> OpenSession(string interfaceId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IDiagnosticSession> OpenUsbSessionAsync(string interfaceId, string usbDevicePath, CancellationToken ct = default) => throw new NotSupportedException();
        public Task CloseSession(string interfaceId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> TryGetSessionIsOpen(string interfaceId, CancellationToken ct = default) =>
            SessionOpenProvider is not null ? SessionOpenProvider() : Task.FromResult(SessionOpen);
        public Task<ObdIIResult> SendObdRequestAsync(string interfaceId, ObdIIRequest request, TimeSpan? timeout = null, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int?> TryReadBatteryMillivoltsAsync(string interfaceId, CancellationToken ct = default) => Task.FromResult<int?>(null);
        public Task<UdsResult> SendUdsRequestAsync(string interfaceId, int canId, byte[] payload, TimeSpan? timeout = null, CancellationToken ct = default) => throw new NotSupportedException();
    }

    [Fact]
    public async Task RunAsync_ScansAll22Ecus_ReturnsResultsWithVinAndDtc()
    {
        // Arrange
        var uds = new FakeUdsService();
        var sessionManager = new FakeSessionManager();
        var logger = new Mock<Microsoft.Extensions.Logging.ILogger>();

        // Configure stubs for first two ECUs (0x7E0, 0x7E1)
        uds.Stub(0x7E0,
            ReadResult<string>.Live(TestVin),
            ReadResult<IReadOnlyList<DtcRecord>>.Live(Array.Empty<DtcRecord>()));
        uds.Stub(0x7E1,
            ReadResult<string>.Unsupported("Stöds ej"),
            ReadResult<IReadOnlyList<DtcRecord>>.Live(Array.Empty<DtcRecord>()));

        var svc = new AutoScanService(uds, sessionManager, logger.Object);

        // Act
        var result = await svc.RunAsync(CancellationToken.None);

        // Assert
        Assert.Equal(UdsCatalogue.Ecus.Count, result.Results.Count);
        
        var ecu0 = result.Results.First(r => r.CanId == 0x7E0);
        Assert.Equal(TestVin, ecu0.Vin);
        Assert.Equal(0, ecu0.DtcCount);
        Assert.Equal(AutoScanEcuStatus.Ok, ecu0.Status);

        var ecu1 = result.Results.First(r => r.CanId == 0x7E1);
        Assert.Equal("", ecu1.Vin);
        Assert.Equal(0, ecu1.DtcCount);
        Assert.Equal(AutoScanEcuStatus.NoResponse, ecu1.Status); // VIN unsupported → NoResponse

        // Verify report file exists
        Assert.True(File.Exists(result.ReportPath));
        var reportText = await File.ReadAllTextAsync(result.ReportPath);
        Assert.Contains("Auto-Scan", reportText);
        Assert.Contains("01 – Motor", reportText);
        Assert.Contains("02 – Växellåda", reportText);
    }

    [Fact]
    public async Task RunAsync_SessionClosesMidScan_RemainingMarkedSkipped()
    {
        var uds = new FakeUdsService();
        var sessionManager = new FakeSessionManager();
        var logger = new Mock<Microsoft.Extensions.Logging.ILogger>();

        // Only first ECU responds, then session closes
        uds.Stub(0x7E0, ReadResult<string>.Live(TestVin), ReadResult<IReadOnlyList<DtcRecord>>.Live(Array.Empty<DtcRecord>()));
        
        // Make session close after first ECU
        var callCount = 0;
        sessionManager.SessionOpenProvider = async () =>
        {
            callCount++;
            return callCount == 1;
        };

        var svc = new AutoScanService(uds, sessionManager, logger.Object);
        var result = await svc.RunAsync(CancellationToken.None);

        Assert.Equal(AutoScanEcuStatus.Ok, result.Results.First(r => r.CanId == 0x7E0).Status);
        Assert.All(result.Results.Skip(1), r => Assert.Equal(AutoScanEcuStatus.Skipped, r.Status));
    }

    [Fact]
    public async Task RunAsync_DtcFound_ReturnsFaultStatus()
    {
        var uds = new FakeUdsService();
        var sessionManager = new FakeSessionManager();
        var logger = new Mock<Microsoft.Extensions.Logging.ILogger>();

        var dtcs = new List<DtcRecord> { new() { Code = "P0171", Status = DtcStatus.Stored, Ecu = "0x7E0" } };
        uds.Stub(0x7E0, ReadResult<string>.Live(TestVin), ReadResult<IReadOnlyList<DtcRecord>>.Live(dtcs));

        var svc = new AutoScanService(uds, sessionManager, logger.Object);
        var result = await svc.RunAsync(CancellationToken.None);

        var ecu0 = result.Results.First(r => r.CanId == 0x7E0);
        Assert.Equal(1, ecu0.DtcCount);
        Assert.Equal(AutoScanEcuStatus.Fault, ecu0.Status);
    }
}