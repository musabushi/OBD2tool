using System;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests.Models;

public sealed class ReadinessModelsTests
{
    [Fact]
    public void ReadinessResult_ParsesPid01Response_Correctly()
    {
        // PID 0x01 response: 41 01 [byte0] [byte1] [byte2] [byte3]
        // byte0 bit7 = MIL, bits0-6 = DTC-count
        // byte1-3 = readiness bitmap (32 monitors, 11 standard)
        // byte0 = 0x80 (MIL=1, DTC-count=0), byte1=0x05, byte2=0x00, byte3=0x00
        var bytes = new byte[] { 0x41, 0x01, 0x80, 0x05, 0x00, 0x00 };
        var result = ReadinessParser.Parse(bytes);

        Assert.True(result.MilOn);
        Assert.Equal(0, result.DtcCount);
        Assert.Equal(11, result.Monitors.Count); // 11 standard monitors
    }

    [Fact]
    public void ReadinessResult_ParsesPid01Response_WithDtcCount()
    {
        // byte0 = 0x85 (MIL=1, DTC-count=5)
        var bytes = new byte[] { 0x41, 0x01, 0x85, 0x05, 0x00, 0x00 };
        var result = ReadinessParser.Parse(bytes);

        Assert.True(result.MilOn);
        Assert.Equal(5, result.DtcCount);
    }

    [Fact]
    public void ReadinessResult_ParsesPid01Response_MilOff()
    {
        // byte0 = 0x00 (MIL=0, DTC-count=0)
        var bytes = new byte[] { 0x41, 0x01, 0x00, 0x00, 0x00, 0x00 };
        var result = ReadinessParser.Parse(bytes);

        Assert.False(result.MilOn);
        Assert.Equal(0, result.DtcCount);
    }

    [Fact]
    public void ReadinessResult_StandardMonitors_ArePresent()
    {
        var bytes = new byte[] { 0x41, 0x01, 0x00, 0xFF, 0xFF, 0xFF }; // all monitors supported and tested
        var result = ReadinessParser.Parse(bytes);

        var monitorNames = result.Monitors.Select(m => m.Name).ToList();
        Assert.Contains("Misfire Monitoring", monitorNames);
        Assert.Contains("Fuel System Monitoring", monitorNames);
        Assert.Contains("Comprehensive Component Monitoring", monitorNames);
        Assert.Contains("Catalyst Monitoring", monitorNames);
        Assert.Contains("Heated Catalyst Monitoring", monitorNames);
        Assert.Contains("Evaporative System Monitoring", monitorNames);
        Assert.Contains("Secondary Air System Monitoring", monitorNames);
        Assert.Contains("Oxygen Sensor Monitoring", monitorNames);
        Assert.Contains("Oxygen Sensor Heater Monitoring", monitorNames);
        Assert.Contains("EGR System Monitoring", monitorNames);
        Assert.Contains("VVT System Monitoring", monitorNames);
    }
}

public sealed class DtcCatalogueTests
{
    [Fact]
    public void Lookup_CommonCodes_ReturnsSwedishDescription()
    {
        Assert.Equal("System för fattig/rik på bank 1", DtcCatalogue.Lookup("P0171"));
        Assert.Equal("Förbränningsfel cylinder 1 (misfire)", DtcCatalogue.Lookup("P0301"));
        Assert.Equal("Katalysator effektivitet under gräns (bank 1)", DtcCatalogue.Lookup("P0420"));
    }

    [Fact]
    public void Lookup_UnknownCode_ReturnsOkandFelkod()
    {
        Assert.Equal("Okänd felkod", DtcCatalogue.Lookup("P9999"));
        Assert.Equal("Okänd felkod", DtcCatalogue.Lookup("X1234"));
        Assert.Equal("Okänd felkod", DtcCatalogue.Lookup(""));
    }

    [Fact]
    public void Lookup_CaseInsensitive()
    {
        Assert.Equal("System för fattig/rik på bank 1", DtcCatalogue.Lookup("p0171"));
        Assert.Equal("System för fattig/rik på bank 1", DtcCatalogue.Lookup("P0171"));
    }
}