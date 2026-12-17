using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using AudiAI.Vehicle.Vag;
using Xunit;

namespace AudiAI.Tests;

/// <summary>
/// The dashboard Battery Voltage card: Live value while a session is open, N/A when the ECU
/// does not support PID 0x42, and always a cleared card (never a stale voltage) once disconnected.
/// </summary>
public sealed class BatteryDashboardTests
{
    private static ObdIIRequest Pid42Request() =>
        new(ObdIIMode.ShowCurrentData, ObdIIProtocol.ControlModuleVoltagePid);

    private static ObdIIRequest Mode01(byte pid) => new(ObdIIMode.ShowCurrentData, pid);

    private static ObdIIResponse BitmapBlock(byte blockPid, params byte[] pids) =>
        new(0x41, blockPid, BuildBitmapForBlock(blockPid, pids));

    private static byte[] BuildBitmapForBlock(byte blockPid, byte[] pids)
    {
        var bitmap = new byte[4];
        foreach (var pid in pids)
        {
            var blockBase = ObdPidSupport.BlockPidFor(pid);
            if (blockBase != blockPid) continue; // PID not in this block
            var index = pid - blockBase - 1;
            bitmap[index / 8] |= (byte)(0x80 >> (index % 8));
        }
        return bitmap;
    }

    private static FakeClient CreateClient(bool isOpen = true)
    {
        var client = new FakeClient { IsOpen = isOpen };
        // Advertise PID 0x00, 0x20, 0x40 chain for PID 0x42 (block 0x40 covers 0x41-0x60)
        // Block 0x00 (0x01-0x20) advertises next block 0x20
        client.Responses[Mode01(0x00)] = BitmapBlock(0x00, 0x20);
        // Block 0x20 (0x21-0x40) advertises next block 0x40
        client.Responses[Mode01(0x20)] = BitmapBlock(0x20, 0x40);
        // Block 0x40 (0x41-0x60) advertises PID 0x42
        client.Responses[Mode01(0x40)] = BitmapBlock(0x40, 0x42);
        return client;
    }

    private static DashboardViewModel CreateDashboard(FakeClient client) =>
        new(
            VehicleProfileRegistry.CreateDefault(),
            new BatteryVoltageService(client));

    [Fact]
    public void Initially_ShowsDisconnected()
    {
        var dashboard = CreateDashboard(new FakeClient());

        Assert.Equal("–", dashboard.BatteryVoltageText);
        Assert.Equal("Frånkopplad", dashboard.BatteryStatusText);
        Assert.Equal(BatteryVoltageStatus.Disconnected, dashboard.BatteryVoltageStatus);
        Assert.Equal(0.0, dashboard.BatteryVoltagePercent);
    }

    [Fact]
    public async Task LiveSession_ShowsVoltageAndLiveStatus()
    {
        var client = CreateClient();
        client.Responses[Pid42Request()] = new ObdIIResponse(0x41, 0x42, [0x31, 0x38]); // 12.6 V
        var dashboard = CreateDashboard(client);

        await dashboard.RefreshBatteryVoltageAsync();

        Assert.Equal("12,60 V", dashboard.BatteryVoltageText);
        Assert.Equal("Live", dashboard.BatteryStatusText);
        Assert.Equal(BatteryVoltageStatus.Live, dashboard.BatteryVoltageStatus);
        Assert.Equal(59.09, dashboard.BatteryVoltagePercent, precision: 1); // (12.6-10)/4.4
    }

    [Fact]
    public async Task UnsupportedPid_ShowsNA()
    {
        var client = CreateClient();
        client.Failures[Pid42Request()] = ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.");
        var dashboard = CreateDashboard(client);

        await dashboard.RefreshBatteryVoltageAsync();

        Assert.Equal("N/A", dashboard.BatteryVoltageText);
        Assert.Equal("Stöds ej", dashboard.BatteryStatusText);
        Assert.Equal(BatteryVoltageStatus.Unsupported, dashboard.BatteryVoltageStatus);
    }

    [Fact]
    public async Task DisconnectedAfterLive_ClearsTheValue_NoStaleReading()
    {
        var client = CreateClient();
        client.Responses[Pid42Request()] = new ObdIIResponse(0x41, 0x42, [0x38, 0x40]); // 14.4 V
        var dashboard = CreateDashboard(client);

        await dashboard.RefreshBatteryVoltageAsync();
        Assert.Equal("14,40 V", dashboard.BatteryVoltageText);

        // Session dropped: client can no longer attach and reports closed.
        client.IsOpen = false;
        client.OpenKeepsClosed = true;
        client.Responses.Clear();

        await dashboard.RefreshBatteryVoltageAsync();

        Assert.Equal("–", dashboard.BatteryVoltageText);
        Assert.Equal("Frånkopplad", dashboard.BatteryStatusText);
        Assert.Equal(BatteryVoltageStatus.Disconnected, dashboard.BatteryVoltageStatus);
        Assert.Equal(0.0, dashboard.BatteryVoltagePercent);
    }

    private sealed class FakeClient : IOBDIIClient
    {
        public Dictionary<ObdIIRequest, ObdIIResponse> Responses { get; } = new();
        public Dictionary<ObdIIRequest, ObdIIResult> Failures { get; } = new();
        public bool IsOpen { get; set; }
        public bool OpenKeepsClosed { get; set; }

        public Task OpenAsync(CancellationToken cancellationToken = default)
        {
            if (!OpenKeepsClosed)
            {
                IsOpen = true;
            }

            return Task.CompletedTask;
        }

        public Task CloseAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = false;
            return Task.CompletedTask;
        }

        public Task<ObdIIResult> SendRequestAsync(
            ObdIIRequest request,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            if (Failures.TryGetValue(request, out var failure))
            {
                return Task.FromResult(failure);
            }

            return Responses.TryGetValue(request, out var response)
                ? Task.FromResult(ObdIIResult.Ok(response))
                : Task.FromResult(ObdIIResult.Failed("No simulated response."));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
