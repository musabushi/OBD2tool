using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.Vehicle;

public sealed class UdsCatalogueTests
{
    [Fact]
    public void Ecus_UseCommonVagPhysicalAddressesAndAreUnique()
    {
        var ecus = UdsCatalogue.Ecus;

        Assert.All(ecus, ecu => Assert.InRange(ecu.CanId, 0x7E0, 0x7E7));
        Assert.Equal(ecus.Select(e => e.CanId).Distinct().Count(), ecus.Count);
        Assert.All(ecus, ecu => Assert.False(string.IsNullOrWhiteSpace(ecu.Name)));
        Assert.All(ecus, ecu => Assert.False(string.IsNullOrWhiteSpace(ecu.Note)));
    }

    [Fact]
    public void Ecus_ContainEngineGearboxAndBrakes()
    {
        Assert.Contains(UdsCatalogue.Ecus, e => e.CanId == 0x7E0 && e.Name == "Motor");
        Assert.Contains(UdsCatalogue.Ecus, e => e.CanId == 0x7E1 && e.Name == "Växellåda");
        Assert.Contains(UdsCatalogue.Ecus, e => e.CanId == 0x7E2 && e.Name == "Bromsar/ABS");
    }

    [Fact]
    public void DidCatalogue_ContainsVin()
    {
        Assert.Contains(UdsCatalogue.Dids, d => d.Did == 0xF190 && d.Key == "vehicle.vin");
        Assert.All(UdsCatalogue.Dids, did => Assert.False(string.IsNullOrWhiteSpace(did.Name)));
    }

    [Fact]
    public void DidCatalogue_DoesNotDuplicateIdentifiers()
    {
        Assert.Equal(
            UdsCatalogue.Dids.Select(d => d.Did).Distinct().Count(),
            UdsCatalogue.Dids.Count);
    }
}
