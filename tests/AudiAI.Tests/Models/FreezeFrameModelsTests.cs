using System.Collections.Generic;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests.Models;

public sealed class FreezeFrameModelsTests
{
    [Fact]
    public void FreezeFrameData_CanBeCreated_WithAllFields()
    {
        var pids = new List<FreezeFramePid>
        {
            new(0x0C, "Motorvarvtal", 2500.0, "rpm", "PID 0x0C"),
            new(0x05, "Kylvätsketemperatur", 95.0, "°C", "PID 0x05"),
        };
        var data = new FreezeFrameData("P0301", pids);

        Assert.Equal("P0301", data.DtcCode);
        Assert.Equal(2, data.PidValues.Count);
        Assert.Equal(0x0C, data.PidValues[0].Pid);
        Assert.Equal(2500.0, data.PidValues[0].Value);
    }

    [Fact]
    public void FreezeFramePid_CanBeCreated_WithAllFields()
    {
        var pid = new FreezeFramePid(0x0C, "Motorvarvtal", 2500.0, "rpm", "PID 0x0C");

        Assert.Equal(0x0C, pid.Pid);
        Assert.Equal("Motorvarvtal", pid.Name);
        Assert.Equal(2500.0, pid.Value);
        Assert.Equal("rpm", pid.Unit);
        Assert.Equal("PID 0x0C", pid.Source);
    }
}

public sealed class EcuIdentificationModelsTests
{
    [Fact]
    public void EcuIdentification_CanBeCreated_WithAllFields()
    {
        var id = new EcuIdentification(
            Vin: "WAUZZZ8P17A123456",
            Manufacturer: "Volkswagen AG",
            EcuSwVersion: "01.23.45",
            SystemName: "Motorelektronik",
            SystemSupplier: "Bosch",
            EcuHwVersion: "HW 1.0",
            EcuSwVersionDetailed: "01.23.45.6789",
            EcuSerial: "1234567890",
            EcuSwDate: "2023-01-15",
            EcuHwDate: "2022-06-10");

        Assert.Equal("WAUZZZ8P17A123456", id.Vin);
        Assert.Equal("Volkswagen AG", id.Manufacturer);
        Assert.Equal("Motorelektronik", id.SystemName);
    }

    [Fact]
    public void EcuIdentification_CanHandleMissingValues()
    {
        var id = new EcuIdentification(
            Vin: "",
            Manufacturer: "",
            EcuSwVersion: "",
            SystemName: "",
            SystemSupplier: "",
            EcuHwVersion: "",
            EcuSwVersionDetailed: "",
            EcuSerial: "",
            EcuSwDate: "",
            EcuHwDate: "");

        Assert.Equal("", id.Vin);
        Assert.Equal("", id.Manufacturer);
        Assert.Equal("", id.SystemName);
    }
}