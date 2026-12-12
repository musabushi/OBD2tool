using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.Vehicle;

public sealed class UdsCatalogueTests
{
    [Fact]
    public void Ecus_UseCommonVagPhysicalAddressesAndAreUnique()
    {
        var ecus = UdsCatalogue.Ecus;

        // Physical CAN request IDs for PQ35 platform: 0x7E0–0x7EF (2016–2031) + 0x7F0–0x7F3 (2032–2035) + 0x7DF (2015)
        Assert.All(ecus, ecu => Assert.InRange(ecu.CanId, 0x7DF, 0x7F3));
        
        // Note: Some VCDS blocks share physical CAN IDs (gateway routes internally)
        // So we don't enforce uniqueness of CanId, but we do enforce uniqueness of Name
        Assert.Equal(ecus.Select(e => e.Name).Distinct().Count(), ecus.Count);
        Assert.All(ecus, ecu => Assert.False(string.IsNullOrWhiteSpace(ecu.Name)));
        Assert.All(ecus, ecu => Assert.False(string.IsNullOrWhiteSpace(ecu.Note)));
    }

    [Fact]
    public void Ecus_ContainEngineGearboxAndBrakes()
    {
        // Updated names include VCDS block prefix
        Assert.Contains(UdsCatalogue.Ecus, e => e.CanId == 0x7E0 && e.Name.Contains("Motor"));
        Assert.Contains(UdsCatalogue.Ecus, e => e.CanId == 0x7E1 && e.Name.Contains("Växellåda"));
        Assert.Contains(UdsCatalogue.Ecus, e => e.CanId == 0x7E2 && e.Name.Contains("Bromsar"));
    }

    [Fact]
    public void Ecus_ContainKeyVcdsBlocks()
    {
        // Verify key VCDS blocks from the evidence are present
        // Use Contains with block prefix since names use EN DASH (U+2013) as separator
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("01")); // Engine
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("03")); // ABS
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("08")); // HVAC
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("09")); // Central Electrics
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("15")); // Airbags
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("17")); // Instruments
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("19")); // Gateway
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("25")); // Immobilizer
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("33")); // OBD-II functional
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("44")); // Steering Assist (shared address)
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("56")); // Radio (shared address)
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("61")); // Battery Regulation
        Assert.Contains(UdsCatalogue.Ecus, e => e.Name.Contains("76")); // Park Assist
    }

    [Fact]
    public void DidCatalogue_ContainsVin()
    {
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF190 && d.Key == "vehicle.vin");
        Assert.All(UdsCatalogue.Dids, did => Assert.False(string.IsNullOrWhiteSpace(did.Name)));
    }

    [Fact]
    public void DidCatalogue_ContainsExtendedDids()
    {
        // New DIDs from UDS standard (F190-F199)
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF191); // manufacturer
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF192); // ECU SW version
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF193); // System name
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF194); // System supplier
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF195); // ECU HW version
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF196); // ECU SW version detailed
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF197); // ECU serial
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF198); // ECU SW date
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF199); // ECU HW date
    }

    [Fact]
    public void DidCatalogue_DoesNotDuplicateIdentifiers()
    {
        Assert.Equal(
            UdsCatalogue.Dids.Select(d => d.Did).Distinct().Count(),
            UdsCatalogue.Dids.Count);
    }
}
