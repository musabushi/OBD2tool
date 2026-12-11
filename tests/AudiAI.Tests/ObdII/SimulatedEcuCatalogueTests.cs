using AudiAI.Communication.Bridge;
using AudiAI.Core.Bridge;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.ObdII;

/// <summary>
/// Every catalogue PID must get a positive, well-formed answer from the simulated ECU that
/// decodes without error and lands inside the sensor's declared [Minimum, Maximum] range.
/// This is the guard that keeps the simulator (and therefore all tests and manual smoke
/// runs) honest as the catalogue grows.
/// </summary>
public sealed class SimulatedEcuCatalogueTests
{
    [Fact]
    public void EveryCataloguePid_IsAnswered_AndDecodesWithinRange()
    {
        var sensors = ObdSensorCatalogue.Create().Where(s => s.ObdPid is not null).ToList();
        Assert.NotEmpty(sensors);

        var ecu = new SimulatedPassThru(attached: true);
        var deviceId = ecu.Open(null);
        var channelId = ecu.Connect(deviceId, "iso15765", 500_000);

        foreach (var sensor in sensors)
        {
            var pid = (byte)sensor.ObdPid!.Value;
            var request = new ObdIIRequest(ObdIIMode.ShowCurrentData, pid);
            ecu.WriteMsgs(channelId, ObdIIProtocol.Encode(request));

            var buffer = new byte[4096];
            var bytesRead = ecu.ReadMsgs(channelId, buffer, out var numMsgs, 1000);
            Assert.True(bytesRead > 0, $"PID 0x{pid:X2} ({sensor.Key}) got no answer");
            Assert.Equal(1, numMsgs);

            var response = ObdIIProtocol.Decode(buffer[..bytesRead]);
            Assert.True(response.EchoesMode(ObdIIMode.ShowCurrentData),
                $"PID 0x{pid:X2} ({sensor.Key}) did not echo mode 01: 0x{response.Mode:X2}");
            Assert.Equal(pid, response.Pid);
            Assert.NotEqual(0x7F, response.Mode); // no negative response for catalogue PIDs

            var value = ObdIIProtocol.DecodeSensorValue(sensor, response.Data.ToArray());
            if (sensor.Minimum is { } min)
            {
                Assert.True(value >= min - 1e-9,
                    $"{sensor.Key}: {value} < Minimum {min}");
            }

            if (sensor.Maximum is { } max)
            {
                Assert.True(value <= max + 1e-9,
                    $"{sensor.Key}: {value} > Maximum {max}");
            }
        }
    }
}
