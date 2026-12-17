using AudiAI.App.Services;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests.Services;

public sealed class VehicleProfileRegistryTests
{
    [Fact]
    public void DefaultRegistry_ContainsAllSixProfiles()
    {
        var registry = VehicleProfileRegistry.CreateDefault();

        Assert.Equal(6, registry.Profiles.Count);
        Assert.Contains(registry.Profiles, p => p.Model == "A3 8P" && p.EngineCode == "BGU");
        Assert.Contains(registry.Profiles, p => p.Model == "A3 8P" && p.EngineCode == "BSE");
        Assert.Contains(registry.Profiles, p => p.Model == "Golf 1K");
        Assert.Contains(registry.Profiles, p => p.Model == "A4 B6");
        Assert.Contains(registry.Profiles, p => p.Model == "Leon 1M");
        Assert.Contains(registry.Profiles, p => p.Model == "Octavia 1U");
    }

    [Fact]
    public void DefaultRegistry_HasNoSelectedProfile()
    {
        var registry = VehicleProfileRegistry.CreateDefault();

        Assert.Null(registry.SelectedProfile);
    }

    [Fact]
    public void SelectingProfile_ChangesSelectedProfile()
    {
        var registry = VehicleProfileRegistry.CreateDefault();

        registry.SelectProfile("vw-golf-1k-2003-apf");

        Assert.Equal("Golf 1K", registry.SelectedProfile!.Model);
        Assert.Equal("APF", registry.SelectedProfile.EngineCode);
    }

    [Fact]
    public void SelectProfile_UnknownKey_KeepsNullSelection()
    {
        var registry = VehicleProfileRegistry.CreateDefault();

        registry.SelectProfile("finns-inte");

        Assert.Null(registry.SelectedProfile);
    }
}
