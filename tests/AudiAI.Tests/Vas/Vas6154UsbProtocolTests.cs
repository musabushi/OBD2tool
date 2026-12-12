using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Usb;
using AudiAI.Communication.Vas;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.Vas;

/// <summary>
/// Tests for the ISO-TP-over-USB-bulk framing of <see cref="Vas6154UsbProtocol"/> using a
/// fake <see cref="IUsbDevice"/>. Frames use ISO 15765-2 extended addressing: the address
/// byte (low byte of the request CAN id, e.g. 0x7E0 → 0xE0) follows the PCI byte.
/// </summary>
public sealed class Vas6154UsbProtocolTests
{
    [Fact]
    public async Task OpenAsync_Fails_WhenBulkEndpointsAreMissing()
    {
        var device = new FakeUsbDevice { BulkInPipeId = null, BulkOutPipeId = 0x02 };
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.OpenAsync(@"\\?\usb#vid_103a&pid_6154#111111");

        Assert.False(result.Success);
        Assert.Contains("endpoints", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SendObdRequestAsync_WritesIsoTpSingleFrame_AndParsesPositiveResponse()
    {
        var device = new FakeUsbDevice();
        // Positive response for Mode 01 PID 0C (RPM = 0x1A 0xF8 -> 1726 rpm), from ECU address 0xE8.
        device.EnqueueRead([0x04, 0xE8, 0x41, 0x0C, 0x1A, 0xF8]);
        using var protocol = new Vas6154UsbProtocol(device);
        await protocol.OpenAsync(@"\\?\usb#vid_103a&pid_6154#111111");

        var result = await protocol.SendObdRequestAsync(new ObdIIRequest(0x01, 0x0C));

        Assert.True(result.Success);
        Assert.NotNull(result.Response);
        Assert.Equal((byte)0x41, result.Response.Mode);
        Assert.Equal((byte)0x0C, result.Response.Pid);
        Assert.Equal(new byte[] { 0x1A, 0xF8 }, result.Response.Data);

        // SF: [len=2][addr 0xE0][mode 01][pid 0C]
        Assert.Single(device.WrittenFrames);
        Assert.Equal(new byte[] { 0x02, 0xE0, 0x01, 0x0C }, device.WrittenFrames[0]);
    }

    [Fact]
    public async Task SendObdRequestAsync_NegativeResponse7F_ReturnsNotSupported()
    {
        var device = new FakeUsbDevice();
        device.EnqueueRead([0x03, 0xE8, 0x7F, 0x01, 0x12]);
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.SendObdRequestAsync(new ObdIIRequest(0x01, 0xFF));

        Assert.False(result.Success);
        Assert.Contains("NRC 0x12", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendObdRequestAsync_DeviceClosed_ReturnsFailed()
    {
        var device = new FakeUsbDevice { IsOpen = false };
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.SendObdRequestAsync(new ObdIIRequest(0x01, 0x0C));

        Assert.False(result.Success);
        Assert.Contains("not open", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(device.WrittenFrames);
    }

    [Fact]
    public async Task SendUdsRequestAsync_WritesIsoTpSingleFrame_AndParsesPayload()
    {
        var device = new FakeUsbDevice();
        device.EnqueueRead([0x03, 0xE8, 0x62, 0xF1, 0x90]);
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.True(result.Success);
        Assert.Equal(new byte[] { 0x62, 0xF1, 0x90 }, result.Data);

        Assert.Single(device.WrittenFrames);
        Assert.Equal(new byte[] { 0x03, 0xE0, 0x22, 0xF1, 0x90 }, device.WrittenFrames[0]);
    }

    [Fact]
    public async Task SendUdsRequestAsync_NegativeResponse_ReturnsNegativeResult()
    {
        var device = new FakeUsbDevice();
        device.EnqueueRead([0x03, 0xE8, 0x7F, 0x22, 0x31]);
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Contains("NRC 0x31", result.Message, StringComparison.Ordinal);
        Assert.Equal(new byte[] { 0x7F, 0x22, 0x31 }, result.Data);
    }

    [Fact]
    public async Task SendUdsRequestAsync_MultiFrameResponse_SendsFlowControlAndReassembles()
    {
        var device = new FakeUsbDevice();
        // 17-byte payload (e.g. VIN read): FF + CF + CF.
        var payload = new byte[] { 0x62, 0xF1, 0x90, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 };
        device.EnqueueRead([0x10, 0x11, 0xE8, payload[0], payload[1], payload[2], payload[3], payload[4]]);
        device.EnqueueRead([0x21, 0xE8, payload[5], payload[6], payload[7], payload[8], payload[9], payload[10]]);
        device.EnqueueRead([0x22, 0xE8, payload[11], payload[12], payload[13], payload[14], payload[15], payload[16]]);
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.True(result.Success);
        Assert.Equal(payload, result.Data);

        // Request SF, then flow control [0x30, 0x00, 0x00] after the first frame.
        Assert.Equal(2, device.WrittenFrames.Count);
        Assert.Equal(new byte[] { 0x03, 0xE0, 0x22, 0xF1, 0x90 }, device.WrittenFrames[0]);
        Assert.Equal(new byte[] { 0x30, 0x00, 0x00 }, device.WrittenFrames[1]);
    }

    [Fact]
    public async Task SendUdsRequestAsync_MultiFrameRequest_WaitsForFlowControlThenSendsConsecutiveFrames()
    {
        var device = new FakeUsbDevice();
        var payload = new byte[20];
        for (var i = 0; i < payload.Length; i++)
        {
            payload[i] = (byte)(i + 1);
        }

        // Device answers the first frame with a flow control frame, then with the response SF.
        device.EnqueueRead([0x30, 0x00, 0x00]); // FC: continue
        device.EnqueueRead([0x02, 0xE8, 0x62, 0xF1]); // response SF (only 2 bytes: 62 F1)
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.SendUdsRequestAsync(0x7E0, payload);

        Assert.True(result.Success);
        Assert.Equal(new byte[] { 0x62, 0xF1 }, result.Data);

        // FF carries 5 bytes, each CF carries 6: 20 = 5 + 6 + 6 + 3 -> FF + 3 CFs.
        Assert.Equal(4, device.WrittenFrames.Count);
        // FF: [0x10 | lenHi][lenLo][addr][first 5 bytes]  (len = 20 = 0x14)
        Assert.Equal(new byte[] { 0x10, 0x14, 0xE0, 1, 2, 3, 4, 5 }, device.WrittenFrames[0]);
        // CF1: [0x21][addr][6 bytes]
        Assert.Equal(new byte[] { 0x21, 0xE0, 6, 7, 8, 9, 10, 11 }, device.WrittenFrames[1]);
        // CF2: [0x22][addr][6 bytes]
        Assert.Equal(new byte[] { 0x22, 0xE0, 12, 13, 14, 15, 16, 17 }, device.WrittenFrames[2]);
        // CF3: [0x23][addr][remaining 3 bytes]
        Assert.Equal(new byte[] { 0x23, 0xE0, 18, 19, 20 }, device.WrittenFrames[3]);
    }

    [Fact]
    public async Task SendUdsRequestAsync_TruncatedSingleFrame_ReturnsFailed()
    {
        var device = new FakeUsbDevice();
        device.EnqueueRead([0x05, 0xE8, 0x62]); // claims 5 payload bytes, has 1
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Contains("truncated", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SendUdsRequestAsync_SequenceMismatch_ReturnsFailed()
    {
        var device = new FakeUsbDevice();
        device.EnqueueRead([0x10, 0x11, 0xE8, 1, 2, 3, 4, 5]); // FF, total 17
        device.EnqueueRead([0x22, 0xE8, 6, 7, 8, 9, 10, 11]); // CF with SN=2, expected 1
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Contains("sequence", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SendUdsRequestAsync_ReadFailure_ReturnsFailedWithoutThrowing()
    {
        var device = new FakeUsbDevice(); // empty read queue -> read fails
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Contains("timeout", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReadBatteryMillivoltsAsync_ReturnsNull_AndSendsNothing()
    {
        var device = new FakeUsbDevice();
        using var protocol = new Vas6154UsbProtocol(device);

        var result = await protocol.ReadBatteryMillivoltsAsync();

        Assert.Null(result);
        Assert.Empty(device.WrittenFrames);
    }

    private sealed class FakeUsbDevice : IUsbDevice
    {
        private readonly Queue<byte[]> _readQueue = new();

        public bool IsOpen { get; set; } = true;
        public byte? BulkInPipeId { get; set; } = 0x81;
        public byte? BulkOutPipeId { get; set; } = 0x02;
        public byte? InterruptInPipeId { get; set; } = 0x83;
        public List<byte[]> WrittenFrames { get; } = [];

        public void EnqueueRead(byte[] payload) => _readQueue.Enqueue(payload);

        public Task<OperationResult> OpenAsync(string devicePath, CancellationToken cancellationToken = default) =>
            Task.FromResult(OperationResult.Ok());

        public Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = false;
            return Task.FromResult(OperationResult.Ok());
        }

        public Task<OperationResult<uint>> WritePipeAsync(
            byte pipeId,
            ReadOnlyMemory<byte> data,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            WrittenFrames.Add(data.ToArray());
            return Task.FromResult(OperationResult<uint>.Ok((uint)data.Length));
        }

        public Task<OperationResult<Memory<byte>>> ReadPipeAsync(
            byte pipeId,
            Memory<byte> buffer,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            if (_readQueue.Count == 0)
            {
                return Task.FromResult(OperationResult<Memory<byte>>.Failed("Read timeout."));
            }

            var payload = _readQueue.Dequeue();
            payload.CopyTo(buffer);
            return Task.FromResult(OperationResult<Memory<byte>>.Ok(buffer.Slice(0, payload.Length)));
        }

        public Task<OperationResult<uint>> ControlTransferAsync(
            byte requestType,
            byte request,
            ushort value,
            ushort index,
            Memory<byte> data,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(OperationResult<uint>.Ok(0));

        public void Dispose() => IsOpen = false;
    }
}
