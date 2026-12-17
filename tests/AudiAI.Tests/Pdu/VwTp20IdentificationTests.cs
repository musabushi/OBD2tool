using AudiAI.Communication.Pdu;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using System.Xml.Linq;
using Xunit;

namespace AudiAI.Tests.Pdu;

public sealed class VwTp20IdentificationTests
{
    [Theory]
    [InlineData(1, "KWP2000/TP20", true)]
    [InlineData(1, "LL_EnginContrModul1KWP2000CAN20", true)]
    [InlineData(1, "UDS", false)]
    [InlineData(0x19, "KWP2000/TP20", false)]
    public void RequiresObservedEngineProfile(byte address, string variant, bool expected) =>
        Assert.Equal(expected, VwTp20Identification.MatchesProfile(address, variant));

    [Fact]
    public void RequiresMatchingMdfRoute()
    {
        var root = XElement.Parse("""
            <MDF>
              <MODULETYPE><ID>14</ID><SHORT_NAME>VAS6154A</SHORT_NAME>
                <RESOURCE IDREF="ID_VAS6154_TP20_CAN1_HS_OBD6_14"/></MODULETYPE>
              <PROTOCOL EID="ID_MSP_VW2000LP_on_TP20"><SHORT_NAME>MSP_VW2000LP_on_TP20</SHORT_NAME><ID>100</ID></PROTOCOL>
              <RESOURCE EID="ID_VAS6154_TP20_CAN1_HS_OBD6_14">
                <BUSTYPE IDREF="ID_ISO_11898_2_DWCAN"/><PROTOCOL IDREF="ID_MSP_VW2000LP_on_TP20"/>
                <PIN_ON_MODULE><PIN_ON_MODULE>6</PIN_ON_MODULE><PINTYPE IDREF="ID_HI"/></PIN_ON_MODULE>
                <PIN_ON_MODULE><PIN_ON_MODULE>14</PIN_ON_MODULE><PINTYPE IDREF="ID_LOW"/></PIN_ON_MODULE>
              </RESOURCE>
            </MDF>
            """);
        Assert.True(VwTp20Identification.HasResource(root));
        root.Descendants("PINTYPE").First().SetAttributeValue("IDREF", "ID_LOW");
        Assert.False(VwTp20Identification.HasResource(root));
        Assert.False(VwTp20Identification.HasResource(new XElement("MDF")));
    }

    internal static FakePduApi Profile(bool forQualification = false)
    {
        var api = new FakePduApi();
        if (forQualification)
        {
            api.Resources = OperationResult<IReadOnlyList<uint>>.Ok([Vas6154Tp20Session.QualifiedEcu01ResourceId]);
        }
        api.ObjectIds[VwTp20Identification.Protocol] = 100;
        api.ObjectIds["CPM_VWTP_DestAddr"] = 158;
        api.ObjectIds["CPM_VWTP_TesterAddr"] = 193;
        api.Template.Clear();
        foreach (var (name, id, value) in new (string, uint, uint)[] {
            ("PhysIdFormat", 157, 0), ("PhysReqIdSetup", 159, 512), ("PhysRespIdSetup", 160, 513),
            ("PhysReqIdCon", 161, 1856), ("PhysRespIdCon", 162, 768) })
        {
            api.ObjectIds["CPM_VWTP_" + name] = id;
            api.Template.Add(new(id, value));
        }
        return api;
    }

    private static Task<KwpIdentification> Read(FakePduApi api, CancellationToken token = default) =>
        VwTp20Identification.IdentifyAsync(api, TimeSpan.FromSeconds(1), token);

    [Fact]
    public async Task ReadsOnlyIdentificationOnStartedChannel()
    {
        using var api = Profile();
        api.NextResponse = [0x5A, 0x9B, 0x31, 0x4B, 0x30];
        var result = await Read(api);
        Assert.Equal("1K0"u8.ToArray(), result.Record.ToArray());
        Assert.Equal(new byte[] { 0x1A, 0x9B }, Assert.Single(api.Sent));
        Assert.Equal(1u, Assert.Single(api.ExpectedResponseIds));
        Assert.True(api.Calls.IndexOf("StartChannel") < api.Calls.IndexOf("StartSendReceive"));
        Assert.True(api.Calls.IndexOf("StopChannel") < api.Calls.IndexOf("Disconnect"));
        Assert.Contains("Destruct", api.Calls);
    }

    [Theory]
    [InlineData(2, 513)]
    [InlineData(1, 514)]
    public async Task AddressMismatchBlocksCommunication(int destination, int setup)
    {
        using var api = Profile();
        api.Destination = (uint)destination;
        api.Template[2] = new(160, (uint)setup);
        await Assert.ThrowsAsync<InvalidDataException>(() => Read(api));
        Assert.DoesNotContain("StartChannel", api.Calls);
        Assert.Empty(api.Sent);
    }

    [Theory]
    [InlineData("5A9B41", 2)]
    [InlineData("5A9B", 1)]
    [InlineData("5A9041", 1)]
    [InlineData("7F1A31", 1)]
    [InlineData("7F1A78", 1)]
    public async Task NoIdentityFromUnverifiedOrNegativeResults(string hex, int id)
    {
        using var api = Profile();
        api.NextResponse = Convert.FromHexString(hex);
        api.ResponseIdentifierOverride = (uint)id;
        await Assert.ThrowsAsync<IOException>(() => Read(api));
        Assert.Single(api.Sent);
        Assert.Empty(api.Cancelled);
        Assert.Contains("Destruct", api.Calls);
    }

    [Fact]
    public async Task TimeoutCancelsOnlyPendingRead()
    {
        using var api = Profile();
        api.EmitTimeout = true;
        await Assert.ThrowsAsync<TimeoutException>(() =>
            VwTp20Identification.IdentifyAsync(api, TimeSpan.FromMilliseconds(100), default));
        Assert.Equal(FakePduApi.CopHandle, Assert.Single(api.Cancelled));
        Assert.Contains("Destruct", api.Calls);
    }

    [Fact]
    public async Task StartErrorPreservesNativeCode()
    {
        using var api = Profile();
        api.StartChannelResult = 0x63;
        var error = await Assert.ThrowsAsync<IOException>(() => Read(api));
        Assert.Contains("0x00000063", error.Message);
        Assert.Empty(api.Sent);
    }

    [Fact]
    public async Task CancellationCleansUp()
    {
        using var api = Profile();
        using var stop = new CancellationTokenSource();
        api.OnStartSendReceive = stop.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Read(api, stop.Token));
        Assert.Single(api.Cancelled);
        Assert.Contains("Destruct", api.Calls);
    }
}
