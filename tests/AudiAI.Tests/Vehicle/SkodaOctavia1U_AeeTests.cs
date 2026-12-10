using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.Vehicle;

public sealed class SkodaOctavia1U_AeeTests
{
    [Fact]
    public void Create_ReturnsCorrectProfile()
    {
        var profile = SkodaOctavia1U_Aee.Create();

        Assert.Equal("Skoda", profile.Manufacturer);
        Assert.Equal("Octavia 1U", profile.Model);
        Assert.Equal(1998, profile.ModelYear);
        Assert.Equal("1.8T", profile.Engine);
        Assert.Equal("AEH", profile.EngineCode);
        Assert.Equal("Bensin", profile.FuelType);
        Assert.Equal("Manuell", profile.Transmission);
        Assert.NotNull(profile.Sensors);
        Assert.NotEmpty(profile.Sensors);
    }
}
