using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.Vehicle;

public sealed class SeatLeon1M_AyzTests
{
    [Fact]
    public void Create_ReturnsCorrectProfile()
    {
        var profile = SeatLeon1M_Ayz.Create();

        Assert.Equal("Seat", profile.Manufacturer);
        Assert.Equal("Leon 1M", profile.Model);
        Assert.Equal(2000, profile.ModelYear);
        Assert.Equal("1.8T 20V", profile.Engine);
        Assert.Equal("AQA", profile.EngineCode);
        Assert.Equal("Bensin", profile.FuelType);
        Assert.Equal("Manuell", profile.Transmission);
        Assert.NotNull(profile.Sensors);
        Assert.NotEmpty(profile.Sensors);
    }
}
