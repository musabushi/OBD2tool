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

    [Fact]
    public async Task Read_WhenOpen_ReturnsLiveVoltage()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Pid42Request()] = new ObdIIResponse(0x41, 0x42, [0x31, 0x38]); // 12.6 V
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Live, result.Status);
        Assert.Equal(12.6, result.Volts!.Value, precision: 3);
        Assert.Equal(1, client.SendCalls);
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
        var client = new FakeClient { IsOpen = true };
        client.Failures[Pid42Request()] = ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.");
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Unsupported, result.Status);
        Assert.Null(result.Volts);
    }

    [Fact]
    public async Task Read_Timeout_ReturnsError()
    {
        var client = new FakeClient { IsOpen = true };
        client.Failures[Pid42Request()] = ObdIIResult.Failed(
            "OBD-II-förfrågan misslyckades: The bridge did not answer obdRequest within 5 s.");
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Error, result.Status);
        Assert.Null(result.Volts);
        Assert.Contains("did not answer", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Read_InvalidResponseFrame_ReturnsError()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Pid42Request()] = new ObdIIResponse(0x41, 0x42, [0x31]); // one byte short
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Error, result.Status);
        Assert.Null(result.Volts);
    }

    [Fact]
    public async Task Read_ClientThrows_ReturnsError()
    {
        var client = new FakeClient { IsOpen = true, ThrowOnSend = true };
        var service = new BatteryVoltageService(client);

        var result = await service.ReadAsync();

        Assert.Equal(BatteryVoltageStatus.Error, result.Status);
    }

    [Fact]
    public async Task Read_NeverRunsParallelRequests()
    {
        var client = new FakeClient { IsOpen = true, SendDelay = TimeSpan.FromMilliseconds(80) };
        client.Responses[Pid42Request()] = new ObdIIResponse(0x41, 0x42, [0x38, 0x40]); // 14.4 V
        var service = new BatteryVoltageService(client);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => service.ReadAsync()));

        Assert.All(results, r => Assert.Equal(BatteryVoltageStatus.Live, r.Status));
        Assert.Equal(1, client.MaxConcurrentSends); // serialized: never more than one in flight
        Assert.Equal(5, client.SendCalls);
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
