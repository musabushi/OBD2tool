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
}
