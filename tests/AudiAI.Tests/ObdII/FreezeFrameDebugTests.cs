#pragma warning disable CS8600, CS8602
using System;
using System.Collections.Generic;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class FreezeFrameDebugTests
{
    [Fact]
    public void ParseFreezeFrameResponse_DirectTest()
    {
        // Simulate the response data for DTC index 0 with 4 PIDs
        // Response data format: [dtcIndex] [pid1] [data1...] [pid2] [data2] ...
        var data = new byte[]
        {
            0x00, // dtcIndex = 0
            0x0C, 0x27, 0x10, // PID 0x0C (RPM), data = 0x2710
            0x05, 0x87,       // PID 0x05 (Coolant), data = 0x87
            0x0F, 0x8C,       // PID 0x0F (IAT)
            0x0B, 0x64,       // PID 0x0B (MAP)
        };

        // Use reflection to call the private ParseFreezeFrameResponse method
        var serviceType = typeof(AudiAI.Communication.ObdII.FreezeFrameService);
        var method = serviceType.GetMethod("ParseFreezeFrameResponse", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        
        var service = new AudiAI.Communication.ObdII.FreezeFrameService(
            new FakeClient(),
            new Microsoft.Extensions.Logging.Abstractions.NullLogger<AudiAI.Communication.ObdII.FreezeFrameService>());

        object resultObj = method.Invoke(service, new object[] { data.ToArray(), 0 });
        FreezeFrameData result = (FreezeFrameData)resultObj!;
        Assert.NotNull(result);

        Console.WriteLine($"DTC Code: {result.DtcCode}");
        Console.WriteLine($"PID Count: {result.PidValues.Count}");
        foreach (var pid in result.PidValues)
        {
            Console.WriteLine($"  PID 0x{pid.Pid:X2}: {pid.Name} = {pid.Value} {pid.Unit} (Source: {pid.Source})");
        }

        Assert.Equal(4, result.PidValues.Count);
        
        var rpm = result.PidValues.First(p => p.Pid == 0x0C);
        Assert.Equal(2500.0, rpm.Value);
        Assert.Equal("rpm", rpm.Unit);

        var coolant = result.PidValues.First(p => p.Pid == 0x05);
        Assert.Equal(95.0, coolant.Value);
        Assert.Equal("°C", coolant.Unit);
    }

    private sealed class FakeClient : IOBDIIClient
    {
        public bool IsOpen => true;
        public Task OpenAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task CloseAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<ObdIIResult> SendRequestAsync(ObdIIRequest request, TimeSpan? timeout = null, CancellationToken ct = default) => Task.FromResult(ObdIIResult.Failed("not used"));
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}