using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using Moq;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class FreezeFrameServiceTests
{
    private const byte PidFreezeFrame = 0x02;

    private sealed class FakeObdIIClient : IOBDIIClient
    {
        private readonly Dictionary<int, Dictionary<byte, byte[]>> _responses = new();

        public bool IsOpen => true;

        public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void QueueFreezeFrameResponse(int dtcIndex, Dictionary<byte, byte[]> pidData)
        {
            _responses[dtcIndex] = pidData;
        }

        public Task<ObdIIResult> SendRequestAsync(ObdIIRequest request, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            if (request.Mode == PidFreezeFrame && request.Data.Count > 0)
            {
                var dtcIndex = request.Data[0];
                if (_responses.TryGetValue(dtcIndex, out var pidData))
                {
                    // Build response data (without mode/pid): [dtcIndex] [pid1] [data1] [pid2] [data2] ...
                    var bytes = new List<byte> { dtcIndex };
                    foreach (var kvp in pidData)
                    {
                        bytes.Add(kvp.Key);
                        bytes.AddRange(kvp.Value);
                    }
                    return Task.FromResult(ObdIIResult.Ok(new ObdIIResponse(0x42, 0x02, bytes)));
                }
            }
            return Task.FromResult(ObdIIResult.Failed("No response configured"));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ReadFreezeFrameAsync_ReadsStandardPids_ReturnsDecodedValues()
    {
        // Arrange
        var pidData = new Dictionary<byte, byte[]>
        {
            [0x0C] = new byte[] { 0x27, 0x10 }, // RPM = (0x2710 / 4) = 10000/4 = 2500 rpm
            [0x05] = new byte[] { 0x87 },       // Coolant = 0x87 - 40 = 135 - 40 = 95°C
            [0x0F] = new byte[] { 0x8C },       // IAT = 0x8C - 40 = 140 - 40 = 100°C
            [0x0B] = new byte[] { 0x64 },       // MAP = 100 kPa
        };
        var client = new FakeObdIIClient();
        client.QueueFreezeFrameResponse(0, pidData);

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<FreezeFrameService>>();
        var svc = new FreezeFrameService(client, logger.Object);

        // Act
        ReadResult<FreezeFrameData> result;
        try
        {
            // First, let's manually test the client response
            var testRequest = new ObdIIRequest(0x02, 0);
            var clientResult = await client.SendRequestAsync(testRequest, TimeSpan.FromSeconds(5), CancellationToken.None);
            Console.WriteLine($"Client result: Success={clientResult.Success}, Message={clientResult.Message}");
            if (clientResult.Response != null)
            {
                Console.WriteLine($"Response Mode=0x{clientResult.Response.Mode:X2}, PID=0x{clientResult.Response.Pid:X2}, Data length={clientResult.Response.Data.Count}");
                Console.WriteLine($"Response Data: [{string.Join(", ", clientResult.Response.Data.Select(b => $"0x{b:X2}"))}]");
            }
            else
            {
                Console.WriteLine("Client response is null!");
            }

            result = await svc.ReadFreezeFrameAsync(dtcIndex: 0, canId: 0x7E0, timeout: TimeSpan.FromSeconds(5), cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Exception: {ex}");
            throw;
        }

        // Debug output
        Console.WriteLine($"Status: {result.Status}");
        Console.WriteLine($"Message: {result.Message}");
        if (result.Value != null)
        {
            Console.WriteLine($"DTC: {result.Value.DtcCode}");
            Console.WriteLine($"PID count: {result.Value.PidValues.Count}");
            foreach (var pid in result.Value.PidValues)
            {
                Console.WriteLine($"  PID 0x{pid.Pid:X2}: {pid.Name} = {pid.Value} {pid.Unit}");
            }
        }
        else
        {
            Console.WriteLine("Value is null");
        }

        // Assert
        Assert.Equal(ReadingStatus.Live, result.Status);
        Assert.NotNull(result.Value);
        Assert.Equal(4, result.Value.PidValues.Count);

        var rpm = result.Value.PidValues.First(p => p.Pid == 0x0C);
        Assert.Equal(2500.0, rpm.Value);
        Assert.Equal("rpm", rpm.Unit);

        var coolant = result.Value.PidValues.First(p => p.Pid == 0x05);
        Assert.Equal(95.0, coolant.Value);
        Assert.Equal("°C", coolant.Unit);
    }

    [Fact]
    public async Task ReadFreezeFrameAsync_NegativeResponse_ReturnsError()
    {
        var client = new FakeObdIIClient();
        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<FreezeFrameService>>();
        var svc = new FreezeFrameService(client, logger.Object);

        var result = await svc.ReadFreezeFrameAsync(dtcIndex: 0, canId: 0x7E0, timeout: TimeSpan.FromSeconds(5), cancellationToken: CancellationToken.None);

        Assert.Equal(ReadingStatus.Error, result.Status);
    }
}