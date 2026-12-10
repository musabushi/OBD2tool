using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.Vehicle;

public sealed class AudiA4B6_AvlTests
{
    [Fact]
    public void Create_ReturnsCorrectProfile()
    {
        var profile = AudiA4B6_Avl.Create();

        Assert.Equal("Audi", profile.Manufacturer);
        Assert.Equal("A4 B6", profile.Model);
        Assert.Equal(2001, profile.ModelYear);
        Assert.Equal("2.4 V6", profile.Engine);
        Assert.Equal("AVL", profile.EngineCode);
        Assert.Equal("Bensin", profile.FuelType);
        Assert.Equal("Manuell", profile.Transmission);
        Assert.NotNull(profile.Sensors);
        Assert.NotEmpty(profile.Sensors);
    }
}
