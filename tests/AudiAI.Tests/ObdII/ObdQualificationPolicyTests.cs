using AudiAI.Communication.ObdII;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class ObdQualificationPolicyTests
{
    [Fact]
    public void VasFlag_SelectsOnlyVasAndDisablesAutomaticTraffic()
    {
        var policy = ObdQualificationPolicy.FromArgs(["--qualify-obd2-vas"]);

        Assert.Equal(ObdQualificationMode.Vas, policy.Mode);
        Assert.True(policy.IsActive);
        Assert.False(policy.AllowsAutomaticTraffic);
        Assert.Equal("VAS 6154", policy.RequiredTechnology);
    }

    [Fact]
    public void J2534Flag_SelectsOnlyJ2534AndDisablesAutomaticTraffic()
    {
        var policy = ObdQualificationPolicy.FromArgs(["--qualify-obd2-j2534"]);

        Assert.Equal(ObdQualificationMode.J2534, policy.Mode);
        Assert.True(policy.IsActive);
        Assert.False(policy.AllowsAutomaticTraffic);
        Assert.Equal("J2534", policy.RequiredTechnology);
    }

    [Fact]
    public void NoFlag_KeepsNormalMode()
    {
        var policy = ObdQualificationPolicy.FromArgs([]);

        Assert.Equal(ObdQualificationMode.None, policy.Mode);
        Assert.False(policy.IsActive);
        Assert.True(policy.AllowsAutomaticTraffic);
        Assert.Null(policy.RequiredTechnology);
    }

    [Fact]
    public void ConflictingFlags_FailClosed()
    {
        Assert.Throws<NotSupportedException>(() => ObdQualificationPolicy.FromArgs(
            ["--qualify-obd2-vas", "--qualify-obd2-j2534"]));
    }
}
