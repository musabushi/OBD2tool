using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;
using AudiAI.Core.Models;
using AudiAI.App.ViewModels;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class FakeObdIIClient : IOBDIIClient
{
    public Dictionary<ObdIIRequest, ObdIIResponse> Responses { get; } = new();
    public Dictionary<ObdIIRequest, ObdIIResult> Failures { get; } = new();
    public List<ObdIIRequest> SentRequests { get; } = [];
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
        SentRequests.Add(request);
        if (Failures.TryGetValue(request, out var failure))
        {
            return Task.FromResult(failure);
        }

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
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            new ObdIIResponse(0x41, 0x00, [0x00, 0x10, 0x00, 0x00]); // announces PID 0x0C
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C)] =
            new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);

        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));
        var sensor = RpmSensor();

        await vm.ReadPidCommand.ExecuteAsync(sensor);

        Assert.Single(vm.Measurements);
        Assert.Equal("engine.rpm", vm.Measurements[0].Key);
        Assert.Equal(714.75, vm.Measurements[0].Value, 2);
        Assert.Equal("rpm", vm.Measurements[0].Unit);
        Assert.Equal(
            [
                new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00),
                new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C)
            ],
            fakeClient.SentRequests);
    }

    [Fact]
    public async Task ReadPid_NotAdvertised_IsUnsupportedWithoutSendingThePidRequest()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            new ObdIIResponse(0x41, 0x00, [0x00, 0x00, 0x00, 0x00]); // announces nothing

        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        await vm.ReadPidCommand.ExecuteAsync(RpmSensor());

        Assert.Empty(vm.Measurements);
        Assert.Contains("annonseras inte", vm.ObdIIResponseText, StringComparison.Ordinal);
        Assert.Equal(
            [new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)],
            fakeClient.SentRequests);
    }

    [Fact]
    public async Task ReadPid_SupportDiscoveryFails_DoesNotSendThePidRequest()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        fakeClient.Failures[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            ObdIIResult.NotSupported("NRC 0x12 for service 0x01.");

        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        await vm.ReadPidCommand.ExecuteAsync(RpmSensor());

        Assert.Empty(vm.Measurements);
        Assert.Contains("skickades inte", vm.ObdIIResponseText, StringComparison.Ordinal);
        Assert.Equal([new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)], fakeClient.SentRequests);
    }

    [Fact]
    public async Task ReadPid_WhenSessionNotOpen_ShowsError()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = false };

        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));
        var sensor = RpmSensor();

        await vm.ReadPidCommand.ExecuteAsync(sensor);

        Assert.Empty(vm.Measurements);
        Assert.Contains("Ingen öppen", vm.ObdIIResponseText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CanSendObdII_WhenSessionOpen_IsTrue()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        Assert.True(vm.CanSendObdII);
    }

    [Fact]
    public void CanSendObdII_WhenSessionNotOpen_IsFalse()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = false };
        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        Assert.False(vm.CanSendObdII);
    }

    [Fact]
    public async Task ReadPid_NegativeAnswer_ShowsUnsupported()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            new ObdIIResponse(0x41, 0x00, [0x00, 0x10, 0x00, 0x00]);
        fakeClient.Failures[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C)] =
            ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.");
        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        await vm.ReadPidCommand.ExecuteAsync(RpmSensor());

        Assert.Empty(vm.Measurements); // unsupported never produces a measurement
        Assert.Contains("stöds ej", vm.ObdIIResponseText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadPid_NoAnswer_ShowsError()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            new ObdIIResponse(0x41, 0x00, [0x00, 0x10, 0x00, 0x00]);
        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        await vm.ReadPidCommand.ExecuteAsync(RpmSensor()); // no response configured for PID 0x0C

        Assert.Empty(vm.Measurements);
        Assert.Contains("Misslyckades", vm.ObdIIResponseText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadVin_Live_ShowsVin()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x00)] =
            new ObdIIResponse(0x49, 0x00, [0x40, 0x00, 0x00, 0x00]);
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02)] =
            new ObdIIResponse(0x49, 0x02, [0x01, .. System.Text.Encoding.ASCII.GetBytes("WAUZZZ8P37A123456")]);
        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        await vm.ReadVinCommand.ExecuteAsync(null);

        Assert.Contains("VIN: WAUZZZ8P37A123456", vm.ObdIIResponseText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadConfirmedDtcs_Live_FillsDtcList()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        // ObdRequestBoundary will request PID 0x00 first to discover support
        // Bitmap 0x00: byte 0 bit 7 (0x80) = PID 0x01, byte 1 bit 3 (0x10) = PID 0x0C
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            new ObdIIResponse(0x41, 0x00, [0x80, 0x10, 0x00, 0x00]); // announces PID 0x01 and PID 0x0C
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x01)] =
            new ObdIIResponse(0x41, 0x01, [0x81, 0x07, 0x65]);
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00)] =
            new ObdIIResponse(0x43, 0x00, [0x01, 0x03, 0x00]); // count 1, P0300 stored
        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        await vm.ReadConfirmedDtcsCommand.ExecuteAsync(null);

        var dtc = Assert.Single(vm.Dtcs);
        Assert.Equal("P0300", dtc.Code);
        Assert.Equal(DtcStatus.Stored, dtc.Status);
        Assert.Contains("1 st", vm.ObdIIResponseText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadPendingDtcs_Live_FillsDtcList()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = true };
        fakeClient.Responses[new ObdIIRequest(ObdIIMode.ShowPendingDTCs, 0x00)] =
            new ObdIIResponse(0x47, 0x00, [0x01, 0x03, 0x00]); // count 1, P0300 pending
        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        await vm.ReadPendingDtcsCommand.ExecuteAsync(null);

        var dtc = Assert.Single(vm.Dtcs);
        Assert.Equal("P0300", dtc.Code);
        Assert.Equal(DtcStatus.Pending, dtc.Status);
    }

    [Fact]
    public async Task ReadVin_WhenSessionNotOpen_ShowsError()
    {
        var fakeClient = new FakeObdIIClient { IsOpen = false };
        var vm = new ObdIIViewModel(new LiveDataService(fakeClient));

        await vm.ReadVinCommand.ExecuteAsync(null);

        Assert.Contains("Ingen öppen", vm.ObdIIResponseText, StringComparison.OrdinalIgnoreCase);
    }
}
