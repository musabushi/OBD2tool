using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.Vehicle;

public sealed class ObdSensorCatalogueTests
{
    [Fact]
    public void Create_IncludesGenericVagSensors()
    {
        var sensors = ObdSensorCatalogue.Create();

        Assert.Contains(sensors, s => s.Key == "fuel.system.status.bank1");
        Assert.Contains(sensors, s => s.Key == "obd.requirements");
        Assert.All(sensors, s => Assert.NotNull(s.Key));
        Assert.All(sensors, s => Assert.NotNull(s.DisplayName));
        Assert.All(sensors, s => Assert.NotNull(s.Unit));
        Assert.All(sensors, s => Assert.NotNull(s.Source));
    }

    [Fact]
    public void Create_DoesNotDuplicateExistingKeys()
    {
        var sensors = ObdSensorCatalogue.Create();
        var keys = sensors.Select(s => s.Key).ToList();

        Assert.Equal(keys.Distinct().Count(), keys.Count);
    }

    [Fact]
    public void Create_AllPidsAreInValidRange()
    {
        var sensors = ObdSensorCatalogue.Create();

        Assert.All(sensors.Where(s => s.ObdPid is not null),
            s => Assert.InRange(s.ObdPid!.Value, 0x01, 0xFF));
    }

    [Fact]
    public void Create_SpecialPids_HaveSpecialDecode()
    {
        var sensors = ObdSensorCatalogue.Create();

        Assert.Equal(ObdPidDecode.LookupByte,
            Assert.Single(sensors, s => s.ObdPid == 0x03).Decode);
        Assert.Equal(ObdPidDecode.O2SensorVoltage,
            Assert.Single(sensors, s => s.ObdPid == 0x14).Decode);
        Assert.Equal(ObdPidDecode.O2SensorVoltage,
            Assert.Single(sensors, s => s.ObdPid == 0x15).Decode);
        Assert.Equal(ObdPidDecode.LookupByte,
            Assert.Single(sensors, s => s.ObdPid == 0x1C).Decode);
        Assert.Equal(ObdPidDecode.FuelPressureRel,
            Assert.Single(sensors, s => s.ObdPid == 0x26).Decode);
        Assert.Equal(ObdPidDecode.LookupByte,
            Assert.Single(sensors, s => s.ObdPid == 0x51).Decode);
    }

    [Fact]
    public void Create_IncludesCommonLivePids()
    {
        var sensors = ObdSensorCatalogue.Create();
        var pids = sensors.Where(s => s.ObdPid is not null).Select(s => s.ObdPid!.Value).ToHashSet();

        Assert.Contains(0x04, pids); // calculated load
        Assert.Contains(0x0C, pids); // rpm
        Assert.Contains(0x0D, pids); // speed
        Assert.Contains(0x0E, pids); // timing advance
        Assert.Contains(0x21, pids); // distance with MIL
        Assert.Contains(0x46, pids); // ambient air temp
        Assert.Contains(0x51, pids); // fuel type
    }
}
