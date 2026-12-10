using AudiAI.App.Services;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.Services;

public sealed class VehicleProfileRegistryTests
{
    [Fact]
    public void DefaultRegistry_ContainsAllFiveProfiles()
    {
        var registry = VehicleProfileRegistry.CreateDefault();

        Assert.Equal(5, registry.Profiles.Count);
        Assert.Contains(registry.Profiles, p => p.Model == "A3 8P");
        Assert.Contains(registry.Profiles, p => p.Model == "Golf 1K");
        Assert.Contains(registry.Profiles, p => p.Model == "A4 B6");
        Assert.Contains(registry.Profiles, p => p.Model == "Leon 1M");
        Assert.Contains(registry.Profiles, p => p.Model == "Octavia 1U");
    }

    [Fact]
    public void DefaultRegistry_StartsWithA3Profile()
    {
        var registry = VehicleProfileRegistry.CreateDefault();

        Assert.Equal("A3 8P", registry.SelectedProfile.Model);
        Assert.Equal("BGU", registry.SelectedProfile.EngineCode);
    }

    [Fact]
    public void SelectingProfile_ChangesSelectedProfile()
    {
        var registry = VehicleProfileRegistry.CreateDefault();

        registry.SelectProfile("vw-golf-1k-2003-apf");

        Assert.Equal("Golf 1K", registry.SelectedProfile.Model);
        Assert.Equal("APF", registry.SelectedProfile.EngineCode);
    }

    [Fact]
    public void SelectProfile_UnknownKey_KeepsCurrentSelection()
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        var before = registry.SelectedProfile;

        registry.SelectProfile("finns-inte");

        Assert.Same(before, registry.SelectedProfile);
    }
}
