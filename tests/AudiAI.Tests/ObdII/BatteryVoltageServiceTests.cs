using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

/// <summary>
/// BatteryVoltageService must reuse the existing OBD-II client, classify every outcome honestly
/// (Live / Disconnected / Unsupported / Error), never send traffic without an open session, and
/// serialize its own requests so nothing runs in parallel.
/// </summary>
public sealed class BatteryVoltageServiceTests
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

    [Fact]
    public async Task Read_WhenOpen_ReturnsLiveVoltage()
    {
        var client = CreateClient();
        client.Responses[Pid42Request()] = new ObdIIResponse(0x41, 0x42, [0x31, 0x38]); // 12.6 V
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Live, result.Status);
        Assert.Equal(12.6, result.Volts!.Value, precision: 3);
        // 4 calls: 0x00, 0x20, 0x40, 0x42
        Assert.Equal(4, client.SendCalls);
    }

    [Fact]
    public async Task Read_WhenNoSession_ReturnsDisconnected_WithoutAnyRequest()
    {
        // OpenKeepsClosed models "no open session exists to attach to".
        var client = new FakeClient { IsOpen = false, OpenKeepsClosed = true };
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Disconnected, result.Status);
        Assert.Null(result.Volts);
        Assert.Equal(0, client.SendCalls); // no vehicle traffic while disconnected
    }

    [Fact]
    public async Task Read_WhenClientCannotAttach_StaysDisconnected()
    {
        var client = new FakeClient { IsOpen = false, OpenKeepsClosed = true };
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Disconnected, result.Status);
        Assert.Equal(1, client.OpenCalls); // attach attempted once, never a real connection
        Assert.Equal(0, client.SendCalls);
    }

    [Fact]
    public async Task Read_NegativeResponse_ReturnsUnsupported()
    {
        var client = CreateClient();
        client.Failures[Pid42Request()] = ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.");
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Unsupported, result.Status);
        Assert.Null(result.Volts);
    }

    [Fact]
    public async Task Read_Timeout_ReturnsError()
    {
        var client = CreateClient();
        client.Failures[Pid42Request()] = ObdIIResult.Failed(
            "OBD-II-förfrågan misslyckades: The bridge did not answer obdRequest within 5 s.");
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Error, result.Status);
        Assert.Null(result.Volts);
        // The error message now comes from the bitmap chain failure when timeout occurs on PID 0x42
        Assert.Contains("misslyckades", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Read_InvalidResponseFrame_ReturnsError()
    {
        var client = CreateClient();
        client.Responses[Pid42Request()] = new ObdIIResponse(0x41, 0x42, [0x31]); // one byte short
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Error, result.Status);
        Assert.Null(result.Volts);
    }

    [Fact]
    public async Task Read_ClientThrows_ReturnsError()
    {
        var client = CreateClient();
        client.ThrowOnSend = true;
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Error, result.Status);
    }

    [Fact]
    public async Task Read_NeverRunsParallelRequests()
    {
        var client = CreateClient();
        client.SendDelay = TimeSpan.FromMilliseconds(80);
        client.Responses[Pid42Request()] = new ObdIIResponse(0x41, 0x42, [0x38, 0x40]); // 14.4 V
        var service = new BatteryVoltageService(client);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => service.ReadAsync()));

        Assert.All(results, r => Assert.Equal(BatteryVoltageStatus.Live, r.Status));
        Assert.Equal(1, client.MaxConcurrentSends); // serialized: never more than one in flight
        // First read: 4 calls (0x00, 0x20, 0x40, 0x42), subsequent reads: 1 call each (0x42 cached)
        Assert.Equal(8, client.SendCalls);
    }

    private sealed class FakeClient : IOBDIIClient
    {
        public Dictionary<ObdIIRequest, ObdIIResponse> Responses { get; } = new();
        public Dictionary<ObdIIRequest, ObdIIResult> Failures { get; } = new();
        public bool IsOpen { get; set; }
        public bool OpenKeepsClosed { get; set; }
        public bool ThrowOnSend { get; set; }
        public TimeSpan SendDelay { get; set; } = TimeSpan.Zero;
        public int OpenCalls { get; private set; }
        public int SendCalls { get; private set; }
        public int MaxConcurrentSends { get; private set; }
        private int _inFlight;

        public Task OpenAsync(CancellationToken cancellationToken = default)
        {
            OpenCalls++;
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

        public async Task<ObdIIResult> SendRequestAsync(
            ObdIIRequest request,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            SendCalls++;
            var now = Interlocked.Increment(ref _inFlight);
            MaxConcurrentSends = Math.Max(MaxConcurrentSends, now);
            try
            {
                if (SendDelay > TimeSpan.Zero)
                {
                    await Task.Delay(SendDelay, cancellationToken);
                }

                if (ThrowOnSend)
                {
                    throw new InvalidOperationException("simulated transport failure");
                }

                if (Failures.TryGetValue(request, out var failure))
                {
                    return failure;
                }

                if (Responses.TryGetValue(request, out var response))
                {
                    return ObdIIResult.Ok(response);
                }

                return ObdIIResult.Failed("No simulated response.");
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
