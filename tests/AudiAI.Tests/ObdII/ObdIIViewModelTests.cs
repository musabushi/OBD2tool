using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;
using AudiAI.Core.Models;
using AudiAI.App.ViewModels;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class FakeObdIIClient : IOBDIIClient
{
    public Dictionary<ObdIIRequest, ObdIIResponse> Responses { get; } = new();
    public bool IsOpen { get; set; }
    public int OpenCalls { get; private set; }
    public int CloseCalls { get; private set; }

    public Task OpenAsync(CancellationToken cancellationToken = default)
    {
        OpenCalls++;
        IsOpen = true;
        return Task.CompletedTask;
    }

    public Task CloseAsync(CancellationToken cancellationToken = default)
    {
        CloseCalls++;
        IsOpen = false;
        return Task.CompletedTask;
    }

    public Task<ObdIIResult> SendRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (Responses.TryGetValue(request, out var response))
        {
            return Task.FromResult(ObdIIResult.Ok(response));
        }

        return Task.FromResult(ObdIIResult.Faked($"No response for mode 0x{request.Mode:X2}, PID 0x{request.Pid:X2}"));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public sealed class ObdIIViewModelTests
{
    private static SensorDefinition RpmSensor() => new()
    {
        Key = "engine.rpm",
        DisplayName = "Motorvarvtal",
        Unit = "rpm",
        Source = "OBD-II Mode 01 PID 0x0C",
        ObdPid = 0x0C,
        Scale = 0.25d,
        Offset = 0d
    };

    [Fact]
    public async Task ReadPid_AddsMeasurement()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C)] =
            new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);

        var vm = new ObdIIViewModel(fakeClient);
        var sensor = RpmSensor();

        await vm.ReadPidCommand.ExecuteAsync(sensor);

        Assert.Single(vm.Measurements);
        Assert.Equal("engine.rpm", vm.Measurements[0].Key);
        Assert.Equal(714.75, vm.Measurements[0].Value, 2);
        Assert.Equal("rpm", vm.Measurements[0].Unit);
    }

    [Fact]
    public async Task ReadPid_WhenSessionNotOpen_ShowsError()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = false };

        var vm = new ObdIIViewModel(fakeClient);
        var sensor = RpmSensor();

        await vm.ReadPidCommand.ExecuteAsync(sensor);

        Assert.Empty(vm.Measurements);
        Assert.Contains("Ingen öppen", vm.ObdIIResponseText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CanSendObdII_WhenSessionOpen_IsTrue()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        var vm = new ObdIIViewModel(fakeClient);

        Assert.True(vm.CanSendObdII);
    }

    [Fact]
    public void CanSendObdII_WhenSessionNotOpen_IsFalse()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = false };
        var vm = new ObdIIViewModel(fakeClient);

        Assert.False(vm.CanSendObdII);
    }
}
