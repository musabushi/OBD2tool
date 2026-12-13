using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace AudiAI.Tests.Uds;

public sealed class AutoScanServiceTests : IDisposable
{
    private readonly DirectoryInfo _reports = Directory.CreateTempSubdirectory("audiai-autoscan-");
    private readonly Mock<IDiagnosticSessionManager> _manager = new();
    private readonly Mock<IDiagnosticSession> _session = new();
    private readonly AutoScanService _service;

    public AutoScanServiceTests()
    {
        _session.SetupGet(x => x.IsOpen).Returns(true);
        _session.SetupGet(x => x.UdsReadRoute).Returns(new UdsReadRoute(0x7E0, 0x7E8, "fake", true));
        _manager.Setup(x => x.TryGetOpenSession("test")).Returns(_session.Object);
        _manager.Setup(x => x.GetAvailableInterfaces(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DiagnosticInterfaceDescriptor[] { new() { Id = "test", DisplayName = "Test", Technology = "Fake" } });
        _service = new(new UdsService(_manager.Object), NullLogger<AutoScanService>.Instance, _reports.FullName);
    }

    [Theory]
    [InlineData("5902FF", AutoScanEcuStatus.Ok, 0)]
    [InlineData("5902FF03000018", AutoScanEcuStatus.Fault, 1)]
    [InlineData("5902FF03", AutoScanEcuStatus.Responded, null)]
    public async Task ScanUsesOnlyPinnedRoute(string hex, AutoScanEcuStatus status, int? count)
    {
        _session.SetupSequence(x => x.SendUdsRequestAsync(0x7E0, It.IsAny<byte[]>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(UdsResult.Ok([0x62, 0xF1, 0x90, .. "WAUZZZ8P37A123456"u8.ToArray()]))
            .ReturnsAsync(UdsResult.Ok(Convert.FromHexString(hex)));
        var context = Assert.IsType<UdsReadContext>(await _service.FindReadContextAsync());
        var result = await _service.RunAsync(context);
        var row = Assert.Single(result.Results);
        Assert.Equal(status, row.Status);
        Assert.Equal(count, row.VerifiedDtcCount);
        Assert.Equal(Assert.Single(_reports.EnumerateFiles()).FullName, result.ReportPath);
        Assert.Contains("Simulator", await File.ReadAllTextAsync(result.ReportPath));
    }

    [Fact]
    public async Task ReplacedSessionSkipsScan()
    {
        var context = Assert.IsType<UdsReadContext>(await _service.FindReadContextAsync());
        _manager.Setup(x => x.TryGetOpenSession("test")).Returns(Mock.Of<IDiagnosticSession>());
        var result = await _service.RunAsync(context);
        Assert.Equal(AutoScanEcuStatus.Skipped, Assert.Single(result.Results).Status);
        Assert.Empty(_reports.EnumerateFiles());
    }

    public void Dispose()
    {
        foreach (var file in _reports.EnumerateFiles("AutoScan_*.txt")) file.Delete();
        _reports.Delete();
    }
}
