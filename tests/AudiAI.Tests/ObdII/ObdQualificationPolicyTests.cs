using AudiAI.Communication.ObdII;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class ObdQualificationPolicyTests
{
    [Fact]
    public void VasFlag_SelectsOnlyVasAndDisablesAutomaticTraffic()
    {
        var policy = ObdQualificationPolicy.FromArgs(["--qualify-obd2-vas", "--qualify-scenario", "HW04"]);

        Assert.Equal(ObdQualificationMode.Vas, policy.Mode);
        Assert.Equal(ObdQualificationScenario.HW04, policy.Scenario);
        Assert.True(policy.IsActive);
        Assert.False(policy.AllowsAutomaticTraffic);
        Assert.Equal("VAS 6154", policy.RequiredTechnology);
    }

    [Fact]
    public void J2534Flag_SelectsOnlyJ2534AndDisablesAutomaticTraffic()
    {
        var policy = ObdQualificationPolicy.FromArgs(["--qualify-obd2-j2534", "--qualify-scenario", "HW10"]);

        Assert.Equal(ObdQualificationMode.J2534, policy.Mode);
        Assert.Equal(ObdQualificationScenario.HW10, policy.Scenario);
        Assert.True(policy.IsActive);
        Assert.False(policy.AllowsAutomaticTraffic);
        Assert.Equal("J2534", policy.RequiredTechnology);
    }

    [Fact]
    public void NoFlag_KeepsNormalMode()
    {
        var policy = ObdQualificationPolicy.FromArgs([]);

        Assert.Equal(ObdQualificationMode.None, policy.Mode);
        Assert.Equal(ObdQualificationScenario.None, policy.Scenario);
        Assert.False(policy.IsActive);
        Assert.True(policy.AllowsAutomaticTraffic);
        Assert.Null(policy.RequiredTechnology);
    }

    [Fact]
    public void ConflictingFlags_FailClosed()
    {
        Assert.Throws<NotSupportedException>(() => ObdQualificationPolicy.FromArgs(
            ["--qualify-obd2-vas", "--qualify-obd2-j2534", "--qualify-scenario", "HW04"]));
    }

    [Theory]
    [InlineData("HW04", ObdQualificationMode.Vas)]
    [InlineData("HW05", ObdQualificationMode.Vas)]
    [InlineData("HW06", ObdQualificationMode.Vas)]
    [InlineData("HW07", ObdQualificationMode.Vas)]
    [InlineData("HW08", ObdQualificationMode.Vas)]
    [InlineData("HW09", ObdQualificationMode.Vas)]
    [InlineData("HW10", ObdQualificationMode.J2534)]
    [InlineData("HW11", ObdQualificationMode.J2534)]
    [InlineData("HW12", ObdQualificationMode.J2534)]
    public void ExplicitScenario_MapsToRequiredTransport(string scenarioName, ObdQualificationMode expectedMode)
    {
        var transport = expectedMode == ObdQualificationMode.Vas ? "--qualify-obd2-vas" : "--qualify-obd2-j2534";
        var policy = ObdQualificationPolicy.FromArgs([transport, "--qualify-scenario", scenarioName]);

        Assert.Equal(expectedMode, policy.Mode);
        Assert.Equal(Enum.Parse<ObdQualificationScenario>(scenarioName), policy.Scenario);
    }

    [Fact]
    public void QualificationWithoutScenario_FailsClosed()
    {
        Assert.Throws<NotSupportedException>(() =>
            ObdQualificationPolicy.FromArgs(["--qualify-obd2-vas"]));
        Assert.Throws<NotSupportedException>(() =>
            ObdQualificationPolicy.FromArgs(["--qualify-obd2-j2534"]));
    }

    [Theory]
    [InlineData("HW00")]
    [InlineData("HW13")]
    [InlineData("hw04")]
    [InlineData("VAS")]
    [InlineData("--qualify-obd2-vas")]
    public void InvalidScenarioIdentifier_FailsClosed(string scenario)
    {
        Assert.Throws<NotSupportedException>(() =>
            ObdQualificationPolicy.FromArgs(["--qualify-obd2-vas", "--qualify-scenario", scenario]));
    }

    [Theory]
    [InlineData("--qualify-obd2-vas", "HW10")]
    [InlineData("--qualify-obd2-vas", "HW11")]
    [InlineData("--qualify-obd2-vas", "HW12")]
    [InlineData("--qualify-obd2-j2534", "HW04")]
    [InlineData("--qualify-obd2-j2534", "HW08")]
    [InlineData("--qualify-obd2-j2534", "HW09")]
    public void MismatchedScenarioAndTransport_FailsClosed(string transport, string scenario)
    {
        Assert.Throws<NotSupportedException>(() =>
            ObdQualificationPolicy.FromArgs([transport, "--qualify-scenario", scenario]));
    }

    [Fact]
    public void ScenarioWithoutTransport_FailsClosed()
    {
        Assert.Throws<NotSupportedException>(() =>
            ObdQualificationPolicy.FromArgs(["--qualify-scenario", "HW04"]));
    }

    [Fact]
    public void DuplicateScenarioFlags_FailClosed()
    {
        Assert.Throws<NotSupportedException>(() => ObdQualificationPolicy.FromArgs(
            ["--qualify-obd2-vas", "--qualify-scenario", "HW04", "--qualify-scenario", "HW05"]));
    }

    [Fact]
    public void BridgeArguments_RoundTripScenario()
    {
        var policy = ObdQualificationPolicy.FromArgs(
            ["--qualify-obd2-j2534", "--qualify-scenario", "HW12"]);
        var reparsed = ObdQualificationPolicy.FromArgs(policy.ToBridgeArguments());

        Assert.Equal(ObdQualificationMode.J2534, reparsed.Mode);
        Assert.Equal(ObdQualificationScenario.HW12, reparsed.Scenario);
    }
}
