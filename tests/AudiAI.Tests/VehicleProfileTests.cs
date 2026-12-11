using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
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

    [Fact]
    public void ObdSensorCatalogue_ContainsAdditionalMode01Pids()
    {
        var catalogue = ObdSensorCatalogue.Create();

        Assert.Contains(catalogue, s => s.Key == "engine.lambda.commanded.bank1");
        Assert.Contains(catalogue, s => s.Key == "engine.fuel.pressure");
        Assert.Contains(catalogue, s => s.Key == "engine.egr.error");
        Assert.Contains(catalogue, s => s.Key == "engine.fuel.level");
        Assert.Contains(catalogue, s => s.Key == "diagnostics.distance.since.codes.cleared");
        Assert.Contains(catalogue, s => s.Key == "engine.oil.temperature");

        var added = catalogue.Where(s => new[]
        {
            "engine.lambda.commanded.bank1",
            "engine.fuel.pressure",
            "engine.egr.error",
            "engine.fuel.level",
            "diagnostics.distance.since.codes.cleared",
            "engine.oil.temperature"
        }.Contains(s.Key)).ToArray();

        Assert.Equal(6, added.Length);

        foreach (var sensor in added)
        {
            Assert.NotNull(sensor.ObdPid);
            Assert.False(string.IsNullOrWhiteSpace(sensor.Unit));
            Assert.NotEqual(0d, sensor.Scale);
        }

        // J1979-kontroll: PID måste matcha rätt storhet, annars visas fel data som rätt.
        Assert.Equal(0x24, added.Single(s => s.Key == "engine.lambda.commanded.bank1").ObdPid);
        Assert.Equal(0x26, added.Single(s => s.Key == "engine.fuel.pressure").ObdPid);
        Assert.Equal(0x29, added.Single(s => s.Key == "engine.egr.error").ObdPid);
        Assert.Equal(0x2F, added.Single(s => s.Key == "engine.fuel.level").ObdPid);
        Assert.Equal(0x31, added.Single(s => s.Key == "diagnostics.distance.since.codes.cleared").ObdPid);
        Assert.Equal(0x5C, added.Single(s => s.Key == "engine.oil.temperature").ObdPid);

        // PID 0x26 (relativt bränsletryck) = A × 3 kPa enligt J1979, inte linjär skala —
        // därför har den Decode = FuelPressureRel som avkodar första byten × 3.
        var fuelPressure = added.Single(s => s.Key == "engine.fuel.pressure");
        Assert.Equal(ObdPidDecode.FuelPressureRel, fuelPressure.Decode);
        Assert.Equal(90d, ObdIIProtocol.DecodeSensorValue(fuelPressure, [0x1E]), 6); // 30 × 3 kPa
    }
}
