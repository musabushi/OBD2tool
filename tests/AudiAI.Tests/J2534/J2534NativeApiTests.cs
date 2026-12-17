using System.Runtime.InteropServices;
using System.Text;
using AudiAI.Communication.J2534;
using AudiAI.Core.Bridge;
using Xunit;
using static AudiAI.Communication.J2534.J2534NativeApi;

namespace AudiAI.Tests.J2534;

public sealed class J2534NativeApiTests
{
    [Fact]
    public void PassthruMsg_MatchesJ2534OneBufferLayout()
    {
        Assert.Equal(24, Marshal.OffsetOf<PassthruMsg>(nameof(PassthruMsg.Data)).ToInt32());
        Assert.Equal(4152, Marshal.SizeOf<PassthruMsg>());
    }

    [Fact]
    public void WriteMsgs_PassesCanIdAndPayloadToDriverWithoutPci()
    {
        var driver = new TestDriver();
        using var api = driver.CreateApi();
        var channel = Connect(api);

        Assert.Equal(2, api.WriteMsgs(channel, [0x01, 0x00]));

        var write = Assert.Single(driver.Writes);
        Assert.Equal(6u, write.ProtocolID);
        Assert.Equal(0x40u, write.TxFlags);
        Assert.Equal(new byte[] { 0, 0, 0x07, 0xE0, 0x01, 0x00 }, MessageBytes(write));
    }

    [Fact]
    public void WriteMsgs_LeavesSegmentationToTheDriverAndInstallsExactFilters()
    {
        var driver = new TestDriver();
        using var api = driver.CreateApi();
        var channel = Connect(api);
        byte[] request = [0x22, 0xF1, 0x90, 0xF1, 0x90, 0xF1, 0x90, 0xF1, 0x90];

        Assert.Equal(request.Length, api.WriteMsgs(channel, request, 0x7E1));
        api.WriteMsgs(channel, request, 0x7E1);

        Assert.Equal(2, driver.Writes.Count);
        Assert.Equal(new byte[] { 0, 0, 0x07, 0xE1 }.Concat(request), MessageBytes(driver.Writes[0]));
        Assert.Collection(driver.Filters,
            filter => AssertFilter(filter, responseLastByte: 0xE8, requestLastByte: 0xE0),
            filter => AssertFilter(filter, responseLastByte: 0xE9, requestLastByte: 0xE1));
    }

    [Fact]
    public void ReadMsgs_DeliversReassembledPayloadFromSelectedCanIdOnly()
    {
        var driver = new TestDriver();
        using var api = driver.CreateApi();
        var channel = Connect(api);
        api.WriteMsgs(channel, [0x22, 0xF1, 0x90], 0x7E1);
        byte[] response = [0x62, 0xF1, 0x90, 1, 2, 3, 4, 5, 6];
        driver.EnqueueReply(0x7E9, [], status: 0x02, extraDataIndex: 0); // RxStart
        driver.EnqueueReply(0x7E1, [], status: 0x09, extraDataIndex: 0); // TxDone
        driver.EnqueueReply(0x7E9, response, status: 0x01); // loopback
        driver.EnqueueReply(0x7E8, response);
        driver.EnqueueReply(0x7E9, response, status: 0x80); // extended addressing
        driver.EnqueueReply(0x7E9, response, status: 0x100); // 29-bit CAN
        driver.EnqueueReply(0x7E9, response, status: 0x10); // padding error
        driver.EnqueueReply(0x7E9, response, protocol: 0x05); // raw CAN
        driver.EnqueueReply(0x7E9, response);
        var buffer = new byte[32];

        var count = api.ReadMsgs(channel, buffer, out var messages, 1000, 0x7E9);

        Assert.Equal(1, messages);
        Assert.Equal(response.Length, count);
        Assert.Equal(response, buffer[..count]);
        Assert.Equal(9, driver.ReadTimeouts.Count);
    }

    [Fact]
    public void ReadMsgs_DefaultPhysicalObdFilterRejectsOtherEcu()
    {
        var driver = new TestDriver();
        using var api = driver.CreateApi();
        var channel = Connect(api);
        api.WriteMsgs(channel, [0x01, 0x0C]);
        driver.EnqueueReply(0x7E9, [0x41, 0x0C, 0xFF, 0xFF]);
        driver.EnqueueReply(0x7E8, [0x41, 0x0C, 0x0F, 0xA0]);
        var buffer = new byte[16];

        var count = api.ReadMsgs(channel, buffer, out var messages, 1000);

        Assert.Equal(1, messages);
        Assert.Equal(new byte[] { 0x41, 0x0C, 0x0F, 0xA0 }, buffer[..count]);
        Assert.Equal(2, driver.ReadTimeouts.Count);
    }

    [Fact]
    public void ReadMsgs_PreservesNegativeResponseAndExcludesExtraBytes()
    {
        var driver = new TestDriver();
        using var api = driver.CreateApi();
        var channel = Connect(api);
        driver.EnqueueReply(0x7E8, [0x7F, 0x22, 0x31, 0xCC], extraDataIndex: 7);
        var buffer = new byte[3];

        var count = api.ReadMsgs(channel, buffer, out var messages, 1000);

        Assert.Equal(1, messages);
        Assert.Equal(3, count);
        Assert.Equal(new byte[] { 0x7F, 0x22, 0x31 }, buffer);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(4u)]
    [InlineData(8u)]
    public void ReadMsgs_RejectsInvalidPayloadBoundary(uint extraDataIndex)
    {
        var driver = new TestDriver();
        using var api = driver.CreateApi();
        var channel = Connect(api);
        driver.EnqueueReply(0x7E8, [0x41, 0x0C, 0xA0], extraDataIndex: extraDataIndex);
        var buffer = new byte[16];

        Assert.Throws<PassThruException>(() => api.ReadMsgs(channel, buffer, out _, 1000));
        Assert.Single(driver.ReadTimeouts);
        Assert.Equal(new byte[16], buffer);
    }

    [Fact]
    public void ReadMsgs_FailsInsteadOfTruncatingAValidPayload()
    {
        var driver = new TestDriver();
        using var api = driver.CreateApi();
        var channel = Connect(api);
        driver.EnqueueReply(0x7E8, [0x41, 0x0C, 0x0F, 0xA0]);
        var buffer = new byte[3];

        Assert.Throws<PassThruException>(() => api.ReadMsgs(channel, buffer, out _, 1000));
        Assert.Single(driver.ReadTimeouts);
        Assert.Equal(new byte[3], buffer);
    }

    [Theory]
    [InlineData(J2534Status.BufferEmpty)]
    [InlineData(J2534Status.Timeout)]
    public void ReadMsgs_IgnoresWrongCanIdAndReturnsNoMessageOnTimeout(int status)
    {
        var driver = new TestDriver { EmptyReadStatus = status };
        using var api = driver.CreateApi();
        var channel = Connect(api);
        driver.EnqueueReply(0x7E9, [0x41, 0x00, 0, 0, 0, 0]);

        Assert.Equal(0, api.ReadMsgs(channel, new byte[16], out var messages, 1000));
        Assert.Equal(0, messages);
        Assert.Equal(2, driver.ReadTimeouts.Count);
    }

    [Fact]
    public void ReadMsgs_ZeroTimeoutPollDoesNotLoopThroughUnrelatedFrames()
    {
        var driver = new TestDriver();
        using var api = driver.CreateApi();
        var channel = Connect(api);
        driver.EnqueueReply(0x7E9, [0x41, 0x0C, 0, 0]);
        driver.EnqueueReply(0x7E8, [0x41, 0x0C, 0, 0]);

        Assert.Equal(0, api.ReadMsgs(channel, new byte[16], out var messages, 0));
        Assert.Equal(0, messages);
        Assert.Equal(0u, Assert.Single(driver.ReadTimeouts));
    }

    [Fact]
    public void ReadMsgs_PreservesDriverErrorWhenNoMessageWasRead()
    {
        var driver = new TestDriver { EmptyReadStatus = J2534Status.DeviceNotConnected };
        using var api = driver.CreateApi();
        var channel = Connect(api);

        var error = Assert.Throws<PassThruException>(() => api.ReadMsgs(channel, new byte[16], out _, 1000));

        Assert.Equal(J2534Status.DeviceNotConnected, error.Status);
        Assert.Contains(TestDriver.ErrorText, error.Message);
        Assert.Single(driver.ReadTimeouts);
    }

    [Fact]
    public void WriteMsgs_FailsWhenDriverReportsNoMessageWritten()
    {
        var driver = new TestDriver { WrittenMessageCount = 0 };
        using var api = driver.CreateApi();
        var channel = Connect(api);

        Assert.Throws<PassThruException>(() => api.WriteMsgs(channel, [0x01, 0x00]));
        Assert.Single(driver.Writes);
    }

    [Fact]
    public void WriteMsgs_RetriesAFilterThatFailedToInstallBeforeSending()
    {
        var driver = new TestDriver();
        using var api = driver.CreateApi();
        var channel = Connect(api);
        driver.NextFilterStatus = J2534Status.Failed;

        var error = Assert.Throws<PassThruException>(() => api.WriteMsgs(channel, [0x22, 0xF1, 0x90], 0x7E1));
        Assert.Equal(J2534Status.Failed, error.Status);
        Assert.Empty(driver.Writes);

        Assert.Equal(3, api.WriteMsgs(channel, [0x22, 0xF1, 0x90], 0x7E1));
        Assert.Equal(3, driver.Filters.Count);
        Assert.Single(driver.Writes);
    }

    [Fact]
    public void Connect_DisconnectsChannelWhenDefaultFilterFails()
    {
        var driver = new TestDriver { NextFilterStatus = J2534Status.Failed };
        using var api = driver.CreateApi();
        var deviceId = api.Open(null);

        var error = Assert.Throws<PassThruException>(() => api.Connect(deviceId, "ISO15765", 500_000));

        Assert.Equal(J2534Status.Failed, error.Status);
        Assert.Single(driver.Filters);
        Assert.Equal(TestDriver.Channel, Assert.Single(driver.DisconnectedChannels));
    }

    private static int Connect(J2534NativeApi api) => api.Connect(api.Open(null), "ISO15765", 500_000);

    private static byte[] MessageBytes(PassthruMsg message) => message.Data[..(int)message.DataSize];

    private static void AssertFilter(Filter filter, byte responseLastByte, byte requestLastByte)
    {
        Assert.Equal(0x03u, filter.Type);
        Assert.All(new[] { filter.Mask, filter.Pattern, filter.Flow }, message =>
        {
            Assert.Equal(6u, message.ProtocolID);
            Assert.Equal(0x40u, message.TxFlags);
        });
        Assert.Equal(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }, MessageBytes(filter.Mask));
        Assert.Equal(new byte[] { 0, 0, 0x07, responseLastByte }, MessageBytes(filter.Pattern));
        Assert.Equal(new byte[] { 0, 0, 0x07, requestLastByte }, MessageBytes(filter.Flow));
    }

    private sealed record Filter(uint Type, PassthruMsg Mask, PassthruMsg Pattern, PassthruMsg Flow);

    private sealed class TestDriver
    {
        public const uint Channel = 17;
        public const string ErrorText = "test driver error";
        private readonly Queue<PassthruMsg> _replies = new();

        public int NextFilterStatus { get; set; }
        public int EmptyReadStatus { get; init; } = J2534Status.BufferEmpty;
        public uint WrittenMessageCount { get; init; } = 1;
        public List<uint> DisconnectedChannels { get; } = [];
        public List<PassthruMsg> Writes { get; } = [];
        public List<Filter> Filters { get; } = [];
        public List<uint> ReadTimeouts { get; } = [];

        public J2534NativeApi CreateApi() => new(
            (string? _, out uint deviceId) => { deviceId = 1; return 0; },
            _ => 0,
            (uint _, uint protocol, uint flags, uint baud, out uint channelId) =>
            {
                Assert.Equal(0x06u, protocol);
                Assert.Equal(0u, flags);
                Assert.Equal(500_000u, baud);
                channelId = Channel;
                return 0;
            },
            channel => { DisconnectedChannels.Add(channel); return 0; },
            WriteMsgs,
            ReadMsgs,
            StartMsgFilter,
            (_, _, _, _) => throw new InvalidOperationException("Unexpected IOCTL."),
            description => { Encoding.ASCII.GetBytes(ErrorText.AsSpan(), description); return 0; });

        public void EnqueueReply(uint canId, byte[] payload, uint status = 0, uint? extraDataIndex = null, uint protocol = 6)
        {
            var message = new PassthruMsg
            {
                ProtocolID = protocol,
                RxStatus = status,
                DataSize = (uint)(4 + payload.Length),
                ExtraDataIndex = extraDataIndex ?? (uint)(4 + payload.Length),
                Data = new byte[4128]
            };
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(message.Data, canId);
            payload.CopyTo(message.Data, 4);
            _replies.Enqueue(message);
        }

        private int WriteMsgs(uint channelId, ref PassthruMsg msg, ref uint numMsgs, uint timeout)
        {
            Assert.Equal(Channel, channelId);
            Assert.Equal(1u, numMsgs);
            Writes.Add(msg);
            numMsgs = WrittenMessageCount;
            return 0;
        }

        private int ReadMsgs(uint channelId, ref PassthruMsg msg, ref uint numMsgs, uint timeout)
        {
            Assert.Equal(Channel, channelId);
            Assert.Equal(1u, numMsgs);
            ReadTimeouts.Add(timeout);
            if (_replies.TryDequeue(out var reply))
            {
                msg = reply;
                return 0;
            }

            numMsgs = 0;
            return EmptyReadStatus;
        }

        private int StartMsgFilter(uint channelId, uint type, ref PassthruMsg mask, ref PassthruMsg pattern,
            ref PassthruMsg flow, out uint filterId)
        {
            Assert.Equal(Channel, channelId);
            Filters.Add(new Filter(type, mask, pattern, flow));
            filterId = (uint)Filters.Count;
            var status = NextFilterStatus;
            NextFilterStatus = 0;
            return status;
        }
    }
}
