using AudiAI.Communication.ObdII;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class ObdScenarioAuthorizationTests
{
    private static ObdIIRequest Mode01(byte pid) => new(ObdIIMode.ShowCurrentData, pid);
    private static ObdIIRequest Mode03() => new(ObdIIMode.ShowConfirmedDTCs);
    private static ObdIIRequest Mode09(byte pid) => new(ObdIIMode.RequestVehicleInformation, pid);

    private static void AssertAllowed(ObdQualificationScenario scenario, params ObdIIRequest[] requests)
    {
        var authorization = ObdScenarioAuthorization.For(scenario);
        foreach (var request in requests)
        {
            Assert.True(
                authorization.IsModeAuthorized(request.Mode),
                $"{scenario}: mode 0x{request.Mode:X2} should be allowed.");
            if (request.HasPid)
            {
                Assert.True(
                    authorization.IsPidAuthorized(request.Mode, request.Pid),
                    $"{scenario}: mode 0x{request.Mode:X2} PID 0x{request.Pid:X2} should be allowed.");
            }
        }
    }

    private static void AssertDenied(ObdQualificationScenario scenario, params ObdIIRequest[] requests)
    {
        var authorization = ObdScenarioAuthorization.For(scenario);
        foreach (var request in requests)
        {
            var allowed = authorization.IsModeAuthorized(request.Mode) &&
                (!request.HasPid || authorization.IsPidAuthorized(request.Mode, request.Pid));
            Assert.False(
                allowed,
                $"{scenario}: mode 0x{request.Mode:X2} PID 0x{request.Pid:X2} should be denied.");
        }
    }

    [Fact]
    public void HW04_AllowsOnlyMode01BitmapBlocks()
    {
        AssertAllowed(ObdQualificationScenario.HW04,
            Mode01(0x00), Mode01(0x20), Mode01(0x40), Mode01(0x60), Mode01(0x80), Mode01(0xA0), Mode01(0xC0), Mode01(0xE0));
        AssertDenied(ObdQualificationScenario.HW04,
            Mode01(0x0C), Mode01(0x42), Mode01(0x05), Mode01(0x01), Mode01(0x03),
            new ObdIIRequest(ObdIIMode.ShowFreezeFrameData, 0x0C),
            Mode03(),
            new ObdIIRequest(ObdIIMode.ShowPendingDTCs),
            Mode09(0x00),
            Mode09(0x02));
    }

    [Fact]
    public void HW05_AllowsOnlyMode01X00AndCoolantPid()
    {
        AssertAllowed(ObdQualificationScenario.HW05, Mode01(0x00), Mode01(0x05));
        AssertDenied(ObdQualificationScenario.HW05,
            Mode01(0x20), Mode01(0x40), Mode01(0x0C), Mode01(0x42), Mode01(0x01),
            Mode03(), Mode09(0x02));
    }

    [Fact]
    public void HW06_AllowsMode01ChainToControlModuleVoltageOnly()
    {
        AssertAllowed(ObdQualificationScenario.HW06,
            Mode01(0x00), Mode01(0x20), Mode01(0x40), Mode01(0x42));
        AssertDenied(ObdQualificationScenario.HW06,
            Mode01(0x60), Mode01(0x05), Mode01(0x0C), Mode01(0x01),
            Mode03(), Mode09(0x02));
    }

    [Fact]
    public void HW07_AllowsOnlyMode01X00AndEngineRpm()
    {
        AssertAllowed(ObdQualificationScenario.HW07, Mode01(0x00), Mode01(0x0C));
        AssertDenied(ObdQualificationScenario.HW07,
            Mode01(0x20), Mode01(0x05), Mode01(0x42), Mode01(0x01),
            Mode03(), Mode09(0x02));
    }

    [Fact]
    public void HW08_AllowsMode03WithPrerequisitesOnly()
    {
        AssertAllowed(ObdQualificationScenario.HW08,
            Mode01(0x00), Mode01(0x01), Mode03());
        AssertDenied(ObdQualificationScenario.HW08,
            Mode01(0x0C), Mode01(0x42), Mode01(0x20),
            new ObdIIRequest(ObdIIMode.ShowPendingDTCs),
            Mode09(0x00), Mode09(0x02));
    }

    [Fact]
    public void HW09_AllowsOnlyMode09SupportAndVin()
    {
        AssertAllowed(ObdQualificationScenario.HW09, Mode09(0x00), Mode09(0x02));
        AssertDenied(ObdQualificationScenario.HW09,
            Mode09(0x01), Mode09(0x04),
            Mode01(0x00), Mode01(0x01), Mode01(0x0C),
            Mode03());
    }

    [Fact]
    public void HW10_AllowsOnlyMode01BitmapBlocks()
    {
        AssertAllowed(ObdQualificationScenario.HW10,
            Mode01(0x00), Mode01(0x20), Mode01(0x40), Mode01(0x60), Mode01(0x80), Mode01(0xA0), Mode01(0xC0), Mode01(0xE0));
        AssertDenied(ObdQualificationScenario.HW10,
            Mode01(0x0C), Mode01(0x42), Mode01(0x05), Mode01(0x01), Mode01(0x03),
            new ObdIIRequest(ObdIIMode.ShowFreezeFrameData, 0x0C),
            Mode03(),
            new ObdIIRequest(ObdIIMode.ShowPendingDTCs),
            Mode09(0x02));
    }

    [Fact]
    public void HW11_AllowsOnlyCoolantVoltageAndRpmWithDiscoveryChain()
    {
        AssertAllowed(ObdQualificationScenario.HW11,
            Mode01(0x00), Mode01(0x20), Mode01(0x40),
            Mode01(0x05), Mode01(0x0C), Mode01(0x42));
        AssertDenied(ObdQualificationScenario.HW11,
            Mode01(0x60), Mode01(0x01), Mode01(0x03), Mode01(0x0D),
            Mode03(), new ObdIIRequest(ObdIIMode.ShowPendingDTCs), Mode09(0x02));
    }

    [Fact]
    public void HW12_AllowsOnlyDtcAndVinServices()
    {
        AssertAllowed(ObdQualificationScenario.HW12,
            Mode01(0x00), Mode01(0x01), Mode03(), Mode09(0x00), Mode09(0x02));
        AssertDenied(ObdQualificationScenario.HW12,
            Mode01(0x20), Mode01(0x0C), Mode01(0x42),
            new ObdIIRequest(ObdIIMode.ShowPendingDTCs),
            Mode09(0x01), Mode09(0x04),
            new ObdIIRequest(ObdIIMode.ShowFreezeFrameData, 0x0C));
    }

    [Fact]
    public void InvalidScenario_HasNoAuthorization()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ObdScenarioAuthorization.For(ObdQualificationScenario.None));
    }
}
