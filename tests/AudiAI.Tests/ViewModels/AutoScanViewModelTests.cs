using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.App.ViewModels;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using Moq;
using Xunit;

namespace AudiAI.Tests.ViewModels;

public sealed class AutoScanViewModelTests
{
    private const string TestVin = "WAUZZZ8P37A123456";

    private sealed class FakeAutoScanService : IAutoScanService
    {
        public AutoScanResult Result { get; set; } = new(
            new List<AutoScanEcuResult>
            {
                new(0x7E0, "01 – Motor", TestVin, 0, AutoScanEcuStatus.Ok, ""),
                new(0x7E1, "02 – Växellåda", "", 0, AutoScanEcuStatus.NoResponse, "Timeout"),
            },
            @"C:\logs\AutoScan_20261212_143000.txt",
            DateTimeOffset.Now,
            DateTimeOffset.Now);

        public Task<UdsReadContext?> FindReadContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<UdsReadContext?>(new UdsReadContext(Mock.Of<IDiagnosticSession>(),
                new AutoScanSource(Guid.NewGuid(), "test", "test", new UdsReadRoute(0x7E0, 0x7E8, "test", true))));

        public Task<AutoScanResult> RunAsync(UdsReadContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result);
    }

    private sealed class FakeSessionManager : IDiagnosticSessionManager
    {
        public bool SessionOpen { get; set; } = true;

        public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DiagnosticInterfaceDescriptor>>(
                SessionOpen ? [new DiagnosticInterfaceDescriptor { Id = "vas6154", DisplayName = "VAS 6154", Technology = "VAS 6154" }] : []);

        public Task<IDiagnosticSession> OpenSession(string interfaceId, CancellationToken ct = default) => Task.FromResult<IDiagnosticSession>(null!);
        public Task<IDiagnosticSession> OpenUsbSessionAsync(string interfaceId, string usbDevicePath, CancellationToken ct = default) => Task.FromResult<IDiagnosticSession>(null!);
        public Task CloseSession(string interfaceId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> TryGetSessionIsOpen(string interfaceId, CancellationToken ct = default) => Task.FromResult(SessionOpen);
        public Task<ObdIIResult> SendObdRequestAsync(string interfaceId, AudiAI.Core.ObdII.ObdIIRequest request, TimeSpan? timeout = null, CancellationToken ct = default) => Task.FromResult<ObdIIResult>(null!);
        public Task<int?> TryReadBatteryMillivoltsAsync(string interfaceId, CancellationToken ct = default) => Task.FromResult<int?>(null);
        public Task<UdsResult> SendUdsRequestAsync(string interfaceId, int canId, byte[] payload, TimeSpan? timeout = null, CancellationToken ct = default) => Task.FromResult<UdsResult>(null!);
    }

    [Fact]
    public async Task StartScanCommand_WhenSessionOpen_RunsScanAndUpdatesUI()
    {
        var scanSvc = new FakeAutoScanService();
        var sessionMgr = new FakeSessionManager();
        var vm = new AutoScanViewModel(scanSvc, sessionMgr);

        await vm.RefreshStateAsync();
        Assert.True(vm.CanScan);

        await vm.StartScanCommand.ExecuteAsync(null);

        Assert.False(vm.IsScanning);
        Assert.Equal(2, vm.Rows.Count);
        Assert.NotNull(vm.ReportPath);
        Assert.Contains("AutoScan_", vm.ReportPath);
    }

    [Fact]
    public void StartScanCommand_WhenNoSession_IsDisabled()
    {
        var scanSvc = new FakeAutoScanService();
        var sessionMgr = new FakeSessionManager { SessionOpen = false };
        var vm = new AutoScanViewModel(scanSvc, sessionMgr);

        Assert.False(vm.CanScan);
        Assert.False(vm.StartScanCommand.CanExecute(null));
    }

    [Fact]
    public async Task StartScanCommand_WhenSessionOpenAndNotScanning_IsEnabled()
    {
        var scanSvc = new FakeAutoScanService();
        var sessionMgr = new FakeSessionManager();
        var vm = new AutoScanViewModel(scanSvc, sessionMgr);

        await vm.RefreshStateAsync();

        Assert.True(vm.CanScan);
        Assert.True(vm.StartScanCommand.CanExecute(null));
    }
}
