using System.Text;
using AudiAI.Communication.Bridge;
using Xunit;

namespace AudiAI.Tests.ObdII;

/// <summary>
/// The simulator must answer the read-only UDS services the Diagnostics page uses, and
/// nothing else: an unknown DID is requestOutOfRange, a write service is serviceNotSupported,
/// and an ECU that is not simulated stays silent (timeout) so tests can prove no traffic is
/// invented.
/// </summary>
public sealed class SimulatedEcuUdsTests
{
    private static (SimulatedPassThru Ecu, int ChannelId) Open()
    {
        var ecu = new SimulatedPassThru(attached: true);
        var deviceId = ecu.Open(null);
        return (ecu, ecu.Connect(deviceId, "iso15765", 500_000));
    }

    private static byte[] Exchange(SimulatedPassThru ecu, int channelId, byte[] payload, int canId)
    {
        ecu.WriteMsgs(channelId, payload, canId);
        var buffer = new byte[512];
        var read = ecu.ReadMsgs(channelId, buffer, out var numMsgs, 1000, canId + 8);
        Assert.Equal(1, numMsgs);
        return buffer[..read];
    }

    [Fact]
    public void ReadDataByIdentifier_ReturnsVin()
    {
        var (ecu, channelId) = Open();

        var response = Exchange(ecu, channelId, [0x22, 0xF1, 0x90], 0x7E0);

        byte[] expected = [0x62, 0xF1, 0x90, .. Encoding.ASCII.GetBytes("WAUZZZ8P37A123456")];
        Assert.Equal(expected, response);
    }

    [Fact]
    public void ReadDtcByStatusMask_ReturnsStoredDtc()
    {
        var (ecu, channelId) = Open();

        var response = Exchange(ecu, channelId, [0x19, 0x02, 0xFF], 0x7E0);

        Assert.Equal(new byte[] { 0x59, 0x02, 0xFF, 0x03, 0x00, 0x00, 0x18 }, response);
    }

    [Fact]
    public void UnknownDid_GetsRequestOutOfRange()
    {
        var (ecu, channelId) = Open();

        var response = Exchange(ecu, channelId, [0x22, 0x12, 0x34], 0x7E0);

        Assert.Equal(new byte[] { 0x7F, 0x22, 0x31 }, response);
    }

    [Fact]
    public void WriteService_GetsServiceNotSupported()
    {
        var (ecu, channelId) = Open();

        var response = Exchange(ecu, channelId, [0x2E, 0xF1, 0x90, 0x01], 0x7E0);

        Assert.Equal(new byte[] { 0x7F, 0x2E, 0x11 }, response);
    }

    [Fact]
    public void GearboxEcu_AnswersOnItsOwnResponseId()
    {
        var (ecu, channelId) = Open();

        var response = Exchange(ecu, channelId, [0x22, 0xF1, 0x90], 0x7E1);

        Assert.Equal(0x62, response[0]);
    }

    [Fact]
    public void UnknownEcu_StaysSilent()
    {
        var (ecu, channelId) = Open();

        ecu.WriteMsgs(channelId, [0x22, 0xF1, 0x90], 0x7E2);

        var buffer = new byte[512];
        var read = ecu.ReadMsgs(channelId, buffer, out var numMsgs, 50, 0x7EA);

        Assert.Equal(0, read);
        Assert.Equal(0, numMsgs);
    }
}
