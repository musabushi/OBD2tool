using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;
using AudiAI.Core.Models;
using AudiAI.App.ViewModels;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class FakeObdIIClientE2E : IOBDIIClient
{
    public Dictionary<ObdIIRequest, ObdIIResponse> Responses { get; } = new();
    public bool IsOpen { get; set; }

    public Task OpenAsync(CancellationToken cancellationToken = default)
    {
        IsOpen = true;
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
        if (Responses.TryGetValue(request, out var response))
        {
            return Task.FromResult(ObdIIResult.Ok(response));
        }

        return Task.FromResult(ObdIIResult.Failed($"No response for mode 0x{request.Mode:X2}, PID 0x{request.Pid:X2}"));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public sealed class ObdIIE2ETests
{
    [Fact]
    public async Task ObdIIViewModel_ReadEngineRpm_EndToEnd()
    {
        // Simulerad ECU som svarar på Mode 01 PID 0x0C (motorvarvtal)
        var client = new FakeObdIIClientE2E { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            new ObdIIResponse(0x41, 0x00, [0x00, 0x10, 0x00, 0x00]); // announces PID 0x0C
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C)] =
            new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]); // 725 rpm

        var vm = new ObdIIViewModel(new LiveDataService(client));
        var rpmSensor = new SensorDefinition
        {
            Key = "engine.rpm",
            DisplayName = "Motorvarvtal",
            Unit = "rpm",
            Source = "OBD-II Mode 01 PID 0x0C",
            ObdPid = 0x0C,
            Scale = 0.25d,
            Offset = 0d
        };

        await vm.ReadPidCommand.ExecuteAsync(rpmSensor);

        Assert.Single(vm.Measurements);
        Assert.Equal("engine.rpm", vm.Measurements[0].Key);
        Assert.Equal(714.75, vm.Measurements[0].Value, 2);
        Assert.Equal("rpm", vm.Measurements[0].Unit);
        Assert.Contains("Motorvarvtal", vm.ObdIIResponseText);
    }

    [Fact]
    public async Task ObdIIViewModel_ReadCoolantTemperature_EndToEnd()
    {
        var client = new FakeObdIIClientE2E { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            new ObdIIResponse(0x41, 0x00, [0x08, 0x00, 0x00, 0x00]); // announces PID 0x05
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x05)] =
            new ObdIIResponse(0x41, 0x05, [0x5A]); // 90°C

        var vm = new ObdIIViewModel(new LiveDataService(client));
        var coolantSensor = new SensorDefinition
        {
            Key = "engine.coolant.temperature",
            DisplayName = "Kylvätsketemperatur",
            Unit = "°C",
            Source = "OBD-II Mode 01 PID 0x05",
            ObdPid = 0x05,
            Scale = 1d,
            Offset = -40d
        };

        await vm.ReadPidCommand.ExecuteAsync(coolantSensor);

        Assert.Single(vm.Measurements);
        Assert.Equal(50d, vm.Measurements[0].Value, 2); // 0x5A = 90, 90-40 = 50
        Assert.Equal("°C", vm.Measurements[0].Unit);
    }

    [Fact]
    public async Task ObdIIViewModel_ReadMultiplePids_AllMeasurementsStored()
    {
        var client = new FakeObdIIClientE2E { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            new ObdIIResponse(0x41, 0x00, [0x00, 0x18, 0x00, 0x00]); // announces PIDs 0x0C and 0x0D
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C)] =
            new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0D)] =
            new ObdIIResponse(0x41, 0x0D, [0x32]); // 50 km/h

        var vm = new ObdIIViewModel(new LiveDataService(client));
        var rpmSensor = new SensorDefinition
        {
            Key = "engine.rpm",
            DisplayName = "Motorvarvtal",
            Unit = "rpm",
            Source = "OBD-II Mode 01 PID 0x0C",
            ObdPid = 0x0C,
            Scale = 0.25d,
            Offset = 0d
        };
        var speedSensor = new SensorDefinition
        {
            Key = "vehicle.speed",
            DisplayName = "Fordonshastighet",
            Unit = "km/h",
            Source = "OBD-II Mode 01 PID 0x0D",
            ObdPid = 0x0D,
            Scale = 1d,
            Offset = 0d
        };

        await vm.ReadPidCommand.ExecuteAsync(rpmSensor);
        await vm.ReadPidCommand.ExecuteAsync(speedSensor);

        Assert.Equal(2, vm.Measurements.Count);
        Assert.Equal(714.75, vm.Measurements[0].Value, 2);
        Assert.Equal(50d, vm.Measurements[1].Value, 2);
    }

    [Fact]
    public async Task ObdIIViewModel_SaveMeasurements_CreatesJsonFile()
    {
        var client = new FakeObdIIClientE2E { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00)] =
            new ObdIIResponse(0x41, 0x00, [0x00, 0x10, 0x00, 0x00]); // announces PID 0x0C
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C)] =
            new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);

        var directory = Path.Combine(Path.GetTempPath(), $"audiai-obdii-{Guid.NewGuid():N}");
        var vm = new ObdIIViewModel(new LiveDataService(client), directory);
        var rpmSensor = new SensorDefinition
        {
            Key = "engine.rpm",
            DisplayName = "Motorvarvtal",
            Unit = "rpm",
            Source = "OBD-II Mode 01 PID 0x0C",
            ObdPid = 0x0C,
            Scale = 0.25d,
            Offset = 0d
        };

        try
        {
            await vm.ReadPidCommand.ExecuteAsync(rpmSensor);
            await vm.SaveMeasurementsCommand.ExecuteAsync(null);

            Assert.Contains("Sparade", vm.ObdIIResponseText);
            var savedFile = Assert.Single(Directory.GetFiles(directory, "*.json"));
            var json = await File.ReadAllTextAsync(savedFile);
            Assert.Contains("engine.rpm", json);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
