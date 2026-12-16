using System.Text;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests;

public sealed class DiagnosticSnapshotServiceTests
{
    private sealed class SnapshotFakeClient : IOBDIIClient
    {
        public Dictionary<ObdIIRequest, ObdIIResult> Responses { get; } = new();

        public bool IsOpen { get; set; }

        public bool OpenKeepsClosed { get; set; }

        public int SendCalls { get; private set; }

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
            SendCalls++;
            return Task.FromResult(Responses.TryGetValue(request, out var result)
                ? result
                : ObdIIResult.Failed("No simulated response."));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private static SensorDefinition Rpm => new()
    {
        Key = "engine.rpm",
        DisplayName = "Motorvarvtal",
        Unit = "rpm",
        Source = "OBD-II Mode 01 PID 0x0C",
        ObdPid = 0x0C,
        Scale = 0.25
    };

    private static SensorDefinition Coolant => new()
    {
        Key = "engine.coolant.temperature",
        DisplayName = "Kylvätsketemperatur",
        Unit = "°C",
        Source = "OBD-II Mode 01 PID 0x05",
        ObdPid = 0x05,
        Scale = 1,
        Offset = -40
    };

    [Fact]
    public async Task Capture_WithoutOpenSession_ReturnsDisconnectedAndSendsNothing()
    {
        var client = new SnapshotFakeClient { IsOpen = false, OpenKeepsClosed = true };
        var service = new DiagnosticSnapshotService(new LiveDataService(client));

        var result = await service.CaptureAsync(AudiA3_8P_Bgu.Create(), [Rpm]);

        Assert.Equal(ReadingStatus.Disconnected, result.Status);
        Assert.Null(result.Snapshot);
        Assert.Equal(0, client.SendCalls);
    }

    [Fact]
    public async Task Capture_ReadsVinDtcsAndOnlyLiveSensors()
    {
        var client = new SnapshotFakeClient { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x00)] =
            ObdIIResult.Ok(new ObdIIResponse(0x49, 0x00, [0x40, 0x00, 0x00, 0x00]));
        client.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02)] =
            ObdIIResult.Ok(new ObdIIResponse(0x49, 0x02, Encoding.ASCII.GetBytes("WAUZZZ8P37A123456")));
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x01)] =
            ObdIIResult.Ok(new ObdIIResponse(0x41, 0x01, [0x81, 0x07, 0x65]));
        client.Responses[new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00)] =
            ObdIIResult.Ok(new ObdIIResponse(0x43, 0x00, [0x01, 0x03, 0x00]));
        client.Responses[new ObdIIRequest(ObdIIMode.ShowPendingDTCs, 0x00)] =
            ObdIIResult.Ok(new ObdIIResponse(0x47, 0x00, [0x01, 0x03, 0x00]));
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C)] =
            ObdIIResult.Ok(new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]));
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x05)] =
            ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.");

        var service = new DiagnosticSnapshotService(new LiveDataService(client));
        var result = await service.CaptureAsync(AudiA3_8P_Bgu.Create(), [Rpm, Coolant]);

        Assert.Equal(ReadingStatus.Live, result.Status);
        Assert.NotNull(result.Snapshot);
        Assert.Equal("WAUZZZ8P37A123456", result.Snapshot!.Vin);
        Assert.Equal(2, result.Snapshot.Dtcs.Count);
        var reading = Assert.Single(result.Snapshot.LiveData);
        Assert.Equal("engine.rpm", reading.Key);
        Assert.Equal(714.75d, reading.Value, 3);
    }
}
