using System;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Core.Bridge;
using Moq;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class ReadinessServiceTests
{
    private const byte PidReadiness = 0x01;

    private static byte[] Pid01Response(bool milOn, int dtcCount, uint bitmap)
    {
        // Response format: 41 01 [byte0] [byte1] [byte2] [byte3]
        var byte0 = (byte)((milOn ? 0x80 : 0x00) | (dtcCount & 0x7F));
        var byte1 = (byte)(bitmap & 0xFF);
        var byte2 = (byte)((bitmap >> 8) & 0xFF);
        var byte3 = (byte)((bitmap >> 16) & 0xFF);
        return new byte[] { 0x41, 0x01, byte0, byte1, byte2, byte3 };
    }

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

    private sealed class FakeObdIIClient : IOBDIIClient
    {
        private byte[]? _nextResponse;
        private ObdIIResult _lastResult = ObdIIResult.Ok(new ObdIIResponse(0x41, 0x01, Array.Empty<byte>()));
        private readonly Dictionary<ObdIIRequest, ObdIIResult> _responses = new();

        public bool IsOpen => true;

        public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void QueueResponse(byte[] bytes)
        {
            _nextResponse = bytes;
            _lastResult = ObdIIResult.Ok(new ObdIIResponse(0x41, 0x01, bytes.AsMemory()[2..].ToArray()));
        }

        public Task<ObdIIResult> SendRequestAsync(ObdIIRequest request, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            if (_responses.TryGetValue(request, out var configured))
            {
                return Task.FromResult(configured);
            }
            if (_nextResponse is not null)
            {
                var result = _lastResult;
                _nextResponse = null;
                return Task.FromResult(result);
            }
            return Task.FromResult(ObdIIResult.Failed("No response queued"));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void SetResponse(ObdIIRequest request, ObdIIResult result) => _responses[request] = result;
    }

    private static FakeObdIIClient CreateClient()
    {
        var client = new FakeObdIIClient();
        // Advertise PID 0x01 support in block 0x00
        client.SetResponse(Mode01(0x00), ObdIIResult.Ok(BitmapBlock(0x00, 0x01)));
        return client;
    }

    [Fact]
    public async Task ReadReadinessAsync_ParsesPid01_MilOnAndDtcCount()
    {
        // Arrange
        var client = CreateClient();
        client.QueueResponse(Pid01Response(milOn: true, dtcCount: 5, bitmap: 0x000007FF)); // MIL=1, 5 DTCs, first 11 bits set
        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<ReadinessService>>();
        var svc = new ReadinessService(client, logger.Object);

        // Act
        var result = await svc.ReadReadinessAsync(cancellationToken: CancellationToken.None);

        // Assert
        Assert.True(result.MilOn);
        Assert.Equal(5, result.DtcCount);
    }

    [Fact]
    public async Task ReadReadinessAsync_MilOff_ReturnsFalse()
    {
        var client = CreateClient();
        client.QueueResponse(Pid01Response(milOn: false, dtcCount: 0, bitmap: 0));
        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<ReadinessService>>();
        var svc = new ReadinessService(client, new Mock<Microsoft.Extensions.Logging.ILogger<ReadinessService>>().Object);

        var result = await svc.ReadReadinessAsync(cancellationToken: CancellationToken.None);

        Assert.False(result.MilOn);
        Assert.Equal(0, result.DtcCount);
    }

    [Fact]
    public async Task ReadReadinessAsync_StandardMonitorsParsed()
    {
        // All 11 standard monitors supported and tested (bitmap 0x7FF = 11 bits set)
        var client = CreateClient();
        client.QueueResponse(Pid01Response(milOn: false, dtcCount: 0, bitmap: 0x7FF));
        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<ReadinessService>>();
        var svc = new ReadinessService(client, logger.Object);

        var result = await svc.ReadReadinessAsync(cancellationToken: CancellationToken.None);

        Assert.Equal(11, result.Monitors.Count);
        Assert.All(result.Monitors, m => Assert.True(m.Supported));
        Assert.All(result.Monitors, m => Assert.True(m.Tested));
        Assert.Contains(result.Monitors, m => m.Name == "Misfire Monitoring");
        Assert.Contains(result.Monitors, m => m.Name == "Catalyst Monitoring");
        Assert.Contains(result.Monitors, m => m.Name == "Oxygen Sensor Heater Monitoring");
    }

    [Fact]
    public async Task ReadReadinessAsync_NegativeResponse_ReturnsEmpty()
    {
        var client = CreateClient();
        // Negative response: 7F 01 12 (sub-function not supported)
        client.QueueResponse(new byte[] { 0x7F, 0x01, 0x12 });
        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<ReadinessService>>();
        var svc = new ReadinessService(client, logger.Object);

        var result = await svc.ReadReadinessAsync(cancellationToken: CancellationToken.None);

        Assert.False(result.MilOn);
        Assert.Equal(0, result.DtcCount);
        Assert.Empty(result.Monitors);
    }
}