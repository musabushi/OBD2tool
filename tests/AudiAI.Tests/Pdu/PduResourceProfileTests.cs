using System;
using System.Threading;
using AudiAI.Communication.Pdu;
using Xunit;

namespace AudiAI.Tests.Pdu;

public sealed class PduResourceProfileTests
{
    [Theory]
    [InlineData("ISO_15765_3_on_ISO_15765_2", 6, 14)]
    [InlineData("ISO_OBD_on_ISO_15765_4", 6, 14)]
    [InlineData("MSP_VW2000LP_on_TP20", 6, 14)]
    [InlineData("MSP_VW2000LP_on_TP16", 6, 14)]
    [InlineData("MSP_KW1281_on_TP16", 6, 14)]
    [InlineData("MSP_KW1281_on_ISO_9141_2", 7, 0)]
    public void FindSingle_ResolvesNamedProfileAgainstTheSelectedModule(string protocol, uint firstPin, uint secondPin)
    {
        var profile = protocol switch
        {
            "ISO_15765_3_on_ISO_15765_2" => PduResourceProfile.UdsIsoTp,
            "ISO_OBD_on_ISO_15765_4" => PduResourceProfile.ObdIsoTp,
            "MSP_VW2000LP_on_TP20" => PduResourceProfile.VwTp20,
            "MSP_VW2000LP_on_TP16" => PduResourceProfile.VwTp16,
            "MSP_KW1281_on_TP16" => PduResourceProfile.Kw1281Tp16,
            _ => PduResourceProfile.Kw1281KLine,
        };
        using var api = new FakePduApi();
        const uint runtimeProtocol = 0x401;
        const uint kLineBus = 0x410;
        const uint kPinType = 0x411;
        const uint selectedModule = FakePduApi.HMod + 1;
        api.ObjectIds[protocol] = runtimeProtocol;
        api.ObjectIds["ISO_9141_2_UART"] = kLineBus;
        api.ObjectIds["K"] = kPinType;

        var result = profile.FindSingle(api, selectedModule, CancellationToken.None);

        Assert.True(result.Success, result.Message);
        Assert.Equal(FakePduApi.ResourceId, result.Value!.ResourceId);
        var query = Assert.Single(api.ResourceQueries);
        Assert.Equal(selectedModule, query.Module);
        Assert.Equal(runtimeProtocol, query.Protocol);
        if (secondPin == 0)
        {
            Assert.Equal(kLineBus, query.Bus);
            Assert.Equal(new PduPin(firstPin, kPinType), Assert.Single(query.Pins));
        }
        else
        {
            Assert.Equal(api.ObjectIds[PduConstants.BusTypeCan], query.Bus);
            Assert.Equal(new[] { new PduPin(firstPin, 0x0103), new PduPin(secondPin, 0x0104) }, query.Pins);
        }
        Assert.Equal(0u, api.CreatedResourceId);
        Assert.Empty(api.Sent);
    }

    [Fact]
    public void FindSingle_RejectsUnsupportedPinWithoutQueryingResources()
    {
        using var api = new FakePduApi();
        api.ObjectIds.Remove("LOW");

        var result = PduResourceProfile.UdsIsoTp.FindSingle(api, FakePduApi.HMod, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("PDUGetObjectId('LOW')=0xC0DE0001", result.Message, StringComparison.Ordinal);
        Assert.Empty(api.ResourceQueries);
    }
}
