using AudiAI.Core.Models;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests;

public sealed class VehicleProfileTests
{
    [Fact]
    public void DefaultProfile_IsStructurallyValid()
    {
        var errors = VehicleProfileValidator.Validate(AudiA3_8P_Bgu.Create());

        Assert.Empty(errors);
    }

    [Fact]
    public void DefaultProfile_DescribesTheSpecifiedVehicle()
    {
        var profile = AudiA3_8P_Bgu.Create();

        Assert.Equal("Audi", profile.Manufacturer);
        Assert.Equal("A3 8P", profile.Model);
        Assert.Equal(2007, profile.ModelYear);
        Assert.Equal("1.6 MPI", profile.Engine);
        Assert.Equal("BGU", profile.EngineCode);
        Assert.Equal("Bensin", profile.FuelType);
        Assert.Equal("Manuell", profile.Transmission);
    }

    [Fact]
    public void NoVin_IsInvented()
    {
        Assert.Null(AudiA3_8P_Bgu.Create().Vin);
    }

    [Fact]
    public void NoSensor_ClaimsSupportBeforeItHasBeenReadFromAVehicle()
    {
        var profile = AudiA3_8P_Bgu.Create();

        Assert.All(profile.Sensors, sensor => Assert.Equal(SensorSupportState.Unknown, sensor.Support));
    }

    [Fact]
    public void EverySensor_HasUnitSourceAndPlausibleDecoding()
    {
        var profile = AudiA3_8P_Bgu.Create();

        foreach (var sensor in profile.Sensors)
        {
            Assert.False(string.IsNullOrWhiteSpace(sensor.Unit), sensor.Key);
            Assert.False(string.IsNullOrWhiteSpace(sensor.Source), sensor.Key);
            Assert.NotEqual(0d, sensor.Scale);
        }
    }

    [Fact]
    public void MisfireCounter_IsNotFakedAsAMode01Pid()
    {
        var misfire = Assert.Single(AudiA3_8P_Bgu.Create().Sensors, s => s.Key == "misfire.total");

        Assert.Null(misfire.ObdPid);
        Assert.Contains("Mode 06", misfire.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateSensorKey_IsRejected()
    {
        var profile = AudiA3_8P_Bgu.Create() with
        {
            Sensors = [AudiA3_8P_Bgu.Create().Sensors[0], AudiA3_8P_Bgu.Create().Sensors[0]]
        };

        var errors = VehicleProfileValidator.Validate(profile);

        Assert.Contains(errors, e => e.Contains("Dubblerad", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MissingEngineCode_IsRejected()
    {
        var profile = AudiA3_8P_Bgu.Create() with { EngineCode = " " };

        var errors = VehicleProfileValidator.Validate(profile);

        Assert.Contains(errors, e => e.Contains("EngineCode", StringComparison.Ordinal));
    }

    [Fact]
    public void InvalidVinLength_IsRejected()
    {
        var profile = AudiA3_8P_Bgu.Create() with { Vin = "WAUZZZ" };

        var errors = VehicleProfileValidator.Validate(profile);

        Assert.Contains(errors, e => e.Contains("VIN", StringComparison.Ordinal));
    }

    [Fact]
    public void SensorDecoding_AppliesScaleAndOffset()
    {
        var coolant = Assert.Single(AudiA3_8P_Bgu.Create().Sensors, s => s.Key == "engine.coolant.temperature");

        var value = (90 * coolant.Scale) + coolant.Offset;

        Assert.Equal(50d, value);
    }
}
