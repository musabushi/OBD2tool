using AudiAI.Communication.Bridge;
using AudiAI.Communication.J2534;
using Xunit;

namespace AudiAI.Tests.J2534;

public sealed class NativePassThruApiTests
{
    [Fact]
    public void NativeApi_PingReportsBackendName()
    {
        var api = new NativePassThruApi(new SimulatedPassThru());
        Assert.Equal("j2534-native", api.Name);
    }

    [Fact]
    public void NativeApi_OpenSimulatedDeviceSucceeds()
    {
        var api = new NativePassThruApi(new SimulatedPassThru());
        var id = api.Open(null);
        Assert.True(id > 0);
        api.Close(id);
    }
}
