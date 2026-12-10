using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.Vehicle;

public sealed class VwGolf1K_ApfTests
{
    [Fact]
    public void Create_ReturnsCorrectProfile()
    {
        var profile = VwGolf1K_Apf.Create();

        Assert.Equal("Volkswagen", profile.Manufacturer);
        Assert.Equal("Golf 1K", profile.Model);
        Assert.Equal(2003, profile.ModelYear);
        Assert.Equal("1.6 MPI", profile.Engine);
        Assert.Equal("APF", profile.EngineCode);
        Assert.Equal("Bensin", profile.FuelType);
        Assert.Equal("Manuell", profile.Transmission);
        Assert.NotNull(profile.Sensors);
        Assert.NotEmpty(profile.Sensors);
    }
}
