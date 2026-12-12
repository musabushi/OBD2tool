using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Usb;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.Vas;

/// <summary>
/// VAS 6154 USB protocol: ISO 15765-2 (ISO-TP) over the USB bulk endpoints, one CAN frame
/// per bulk transfer, using extended addressing so the CAN id rides in every frame
/// (address byte = low byte of the request id, e.g. 0x7E0 → 0xE0).
/// EXPERIMENTAL: the exact bulk framing of the VAS 6154 is not vendor-documented; this is
/// the ISO-TP-standard encoding and must be verified against a USB capture before it is
/// trusted on a vehicle.
/// </summary>
internal sealed class Vas6154UsbProtocol : IDisposable
{
    /// <summary>OBD-II request CAN id on the powertrain bus (same as the J2534 configuration).</summary>
    internal const int ObdRequestCanId = 0x7E0;

    private const int MaxIsoTpMessageLength = 4095; // classic ISO-TP 12-bit length field
    private const int BulkBufferSize = 4096;
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    private readonly IUsbDevice _device;
    private bool _disposed;

    public Vas6154UsbProtocol(IUsbDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
    }

    public bool IsOpen => !_disposed && _device.IsOpen;

    /// <summary>Opens the USB device and verifies the bulk endpoints are present.</summary>
    public async Task<OperationResult> OpenAsync(string devicePath, CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return OperationResult.Failed("Protocol disposed.");
        }

        var result = await _device.OpenAsync(devicePath, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            return result;
        }

        if (_device.BulkInPipeId is null || _device.BulkOutPipeId is null)
        {
            return OperationResult.Failed("Required bulk endpoints not found.");
        }

        return OperationResult.Ok();
    }

    /// <summary>Sends a read-only OBD-II request and parses the ISO-TP response.</summary>
    public async Task<ObdIIResult> SendObdRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var payload = new byte[2 + request.Data.Count];
        payload[0] = request.Mode;
        payload[1] = request.Pid;
        for (var i = 0; i < request.Data.Count; i++)
        {
            payload[2 + i] = request.Data[i];
        }

        var message = await SendAndReceiveAsync(ObdRequestCanId, payload, timeout, cancellationToken)
            .ConfigureAwait(false);
        if (!message.Success)
        {
            return ObdIIResult.Failed(message.Message);
        }

        return ParseObdResponse(message.Value!, request.Mode);
    }

    /// <summary>Sends a read-only UDS request (0x22 / 0x19 0x02) and returns the raw response.</summary>
    public async Task<UdsResult> SendUdsRequestAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (payload is null || payload.Length == 0)
        {
            return UdsResult.Failed("Empty UDS payload.");
        }

        var message = await SendAndReceiveAsync(canId, payload, timeout, cancellationToken)
            .ConfigureAwait(false);
        if (!message.Success)
        {
            return UdsResult.Failed(message.Message);
        }

        var data = message.Value!;
        if (data.Count >= 3 && data[0] == 0x7F)
        {
            return UdsResult.Negative(
                data.ToArray(),
                $"NRC 0x{data[2]:X2} for service 0x{data[1]:X2}.");
        }

        return UdsResult.Ok(data.ToArray());
    }

    /// <summary>
    /// Read-only battery voltage over USB is not exposed by a documented VAS 6154 call;
    /// always null (never sends anything to the vehicle).
    /// </summary>
    public Task<int?> ReadBatteryMillivoltsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<int?>(null);

    /// <summary>Sends one ISO-TP message and waits for the complete response message.</summary>
    private async Task<OperationResult<IReadOnlyList<byte>>> SendAndReceiveAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        if (!IsOpen)
        {
            return OperationResult<IReadOnlyList<byte>>.Failed("USB device not open.");
        }

        if (payload.Length > MaxIsoTpMessageLength)
        {
            return OperationResult<IReadOnlyList<byte>>.Failed("Payload exceeds ISO-TP maximum (4095 bytes).");
        }

        try
        {
            await SendIsoTpMessageAsync(canId, payload, timeout ?? DefaultTimeout, cancellationToken)
                .ConfigureAwait(false);

            return await ReceiveIsoTpMessageAsync(timeout ?? DefaultTimeout, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<IReadOnlyList<byte>>.Failed("Operation cancelled.");
        }
        catch (Exception ex)
        {
            return OperationResult<IReadOnlyList<byte>>.Failed($"USB communication error: {ex.Message}");
        }
    }

    /// <summary>Encodes and transmits one ISO-TP message (SF, or FF + CFs after a flow control frame).</summary>
    private async Task SendIsoTpMessageAsync(
        int canId,
        byte[] payload,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var address = (byte)(canId & 0xFF);
        byte[] firstFrame;

        if (payload.Length <= 6)
        {
            // Single frame with extended addressing: [0x0N][addr][data...]
            firstFrame = new byte[2 + payload.Length];
            firstFrame[0] = (byte)payload.Length;
            firstFrame[1] = address;
            Buffer.BlockCopy(payload, 0, firstFrame, 2, payload.Length);
            await WriteFrameAsync(firstFrame, cancellationToken).ConfigureAwait(false);
            return;
        }

        // First frame: [0x10 | lenHi][lenLo][addr][first 5 bytes]
        firstFrame = new byte[8];
        firstFrame[0] = (byte)(0x10 | ((payload.Length >> 8) & 0x0F));
        firstFrame[1] = (byte)(payload.Length & 0xFF);
        firstFrame[2] = address;
        Buffer.BlockCopy(payload, 0, firstFrame, 3, 5);
        await WriteFrameAsync(firstFrame, cancellationToken).ConfigureAwait(false);

        // Wait for the flow control frame from the device.
        var flowControl = await ReceiveIsoTpMessageAsync(timeout, cancellationToken).ConfigureAwait(false);
        if (!flowControl.Success)
        {
            throw new InvalidOperationException(flowControl.Message);
        }

        var fc = flowControl.Value!;
        if (fc.Count < 1 || (fc[0] & 0xF0) != 0x30)
        {
            throw new InvalidOperationException("Expected a flow control frame from the device.");
        }

        var flowStatus = fc[0] & 0x0F;
        if (flowStatus == 1)
        {
            throw new InvalidOperationException("Device signalled ISO-TP overflow.");
        }

        if (flowStatus == 2)
        {
            throw new InvalidOperationException("Device asked to wait (WAIT) - not supported.");
        }

        var blockSize = fc.Count >= 2 ? fc[1] : (byte)0;
        var stMin = fc.Count >= 3 ? fc[2] : (byte)0;
        var stMinDelay = TimeSpan.FromMilliseconds(stMin > 0x7F ? (stMin - 0xF0) * 0.1 : stMin);

        // Consecutive frames: [0x20 | SN][addr][up to 6 bytes]
        var offset = 5;
        var sequenceNumber = 1;
        var sentInBlock = 0;
        while (offset < payload.Length)
        {
            var chunk = Math.Min(6, payload.Length - offset);
            var frame = new byte[2 + chunk];
            frame[0] = (byte)(0x20 | (sequenceNumber & 0x0F));
            frame[1] = address;
            Buffer.BlockCopy(payload, offset, frame, 2, chunk);
            await WriteFrameAsync(frame, cancellationToken).ConfigureAwait(false);

            offset += chunk;
            sequenceNumber = (sequenceNumber + 1) & 0x0F;
            sentInBlock++;

            if (blockSize != 0 && sentInBlock >= blockSize && offset < payload.Length)
            {
                // Block complete: wait for the next flow control frame.
                var nextFc = await ReceiveIsoTpMessageAsync(timeout, cancellationToken).ConfigureAwait(false);
                if (!nextFc.Success || nextFc.Value!.Count < 1 || (nextFc.Value[0] & 0xF0) != 0x30)
                {
                    throw new InvalidOperationException("Expected a flow control frame from the device.");
                }

                sentInBlock = 0;
            }

            if (stMinDelay > TimeSpan.Zero)
            {
                await Task.Delay(stMinDelay, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Reads bulk transfers until one complete ISO-TP message has been reassembled.</summary>
    private async Task<OperationResult<IReadOnlyList<byte>>> ReceiveIsoTpMessageAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[BulkBufferSize];
        var read = await _device.ReadPipeAsync(_device.BulkInPipeId!.Value, buffer, timeout, cancellationToken)
            .ConfigureAwait(false);
        if (!read.Success)
        {
            return OperationResult<IReadOnlyList<byte>>.Failed(read.Message);
        }

        var frame = read.Value!.ToArray();
        if (frame.Length == 0)
        {
            return OperationResult<IReadOnlyList<byte>>.Failed("Empty frame from device.");
        }

        var pciType = frame[0] & 0xF0;
        switch (pciType)
        {
            case 0x00: // Single frame: [0x0N][addr][data...]
            {
                var length = frame[0] & 0x0F;
                if (frame.Length < 2 + length)
                {
                    return OperationResult<IReadOnlyList<byte>>.Failed("Truncated single frame.");
                }

                var payload = new byte[length];
                Buffer.BlockCopy(frame, 2, payload, 0, length);
                return OperationResult<IReadOnlyList<byte>>.Ok(payload);
            }

            case 0x10: // First frame: [0x10|hi][lo][addr][5 bytes], then send flow control
            {
                if (frame.Length < 3)
                {
                    return OperationResult<IReadOnlyList<byte>>.Failed("Truncated first frame.");
                }

                var totalLength = ((frame[0] & 0x0F) << 8) | frame[1];
                if (totalLength is < 8 or > MaxIsoTpMessageLength)
                {
                    return OperationResult<IReadOnlyList<byte>>.Failed($"Invalid ISO-TP length {totalLength}.");
                }

                var message = new byte[totalLength];
                var firstChunk = Math.Min(5, frame.Length - 3);
                Buffer.BlockCopy(frame, 3, message, 0, firstChunk);
                var offset = firstChunk;

                // Flow control: continue, no block-size limit, no STmin.
                await WriteFrameAsync([0x30, 0x00, 0x00], cancellationToken).ConfigureAwait(false);

                var expectedSequence = 1;
                while (offset < totalLength)
                {
                    var cfRead = await _device.ReadPipeAsync(_device.BulkInPipeId.Value, buffer, timeout, cancellationToken)
                        .ConfigureAwait(false);
                    if (!cfRead.Success)
                    {
                        return OperationResult<IReadOnlyList<byte>>.Failed(cfRead.Message);
                    }

                    var cf = cfRead.Value!.ToArray();
                    if (cf.Length < 2 || (cf[0] & 0xF0) != 0x20)
                    {
                        return OperationResult<IReadOnlyList<byte>>.Failed("Expected a consecutive frame.");
                    }

                    if ((cf[0] & 0x0F) != (expectedSequence & 0x0F))
                    {
                        return OperationResult<IReadOnlyList<byte>>.Failed("ISO-TP sequence number mismatch.");
                    }

                    var chunk = Math.Min(6, totalLength - offset);
                    if (cf.Length < 2 + chunk)
                    {
                        return OperationResult<IReadOnlyList<byte>>.Failed("Truncated consecutive frame.");
                    }

                    Buffer.BlockCopy(cf, 2, message, offset, chunk);
                    offset += chunk;
                    expectedSequence = (expectedSequence + 1) & 0x0F;
                }

                return OperationResult<IReadOnlyList<byte>>.Ok(message);
            }

            case 0x30: // Flow control frame (only valid as a response to our first frame)
                return OperationResult<IReadOnlyList<byte>>.Ok(frame);

            default:
                return OperationResult<IReadOnlyList<byte>>.Failed(
                    $"Unknown ISO-TP PCI type 0x{frame[0]:X2}.");
        }
    }

    private async Task WriteFrameAsync(byte[] frame, CancellationToken cancellationToken)
    {
        var write = await _device.WritePipeAsync(
            _device.BulkOutPipeId!.Value,
            frame,
            WriteTimeout,
            cancellationToken).ConfigureAwait(false);
        if (!write.Success)
        {
            throw new InvalidOperationException(write.Message);
        }
    }

    private static ObdIIResult ParseObdResponse(IReadOnlyList<byte> payload, byte requestMode)
    {
        if (payload.Count < 2)
        {
            return ObdIIResult.Failed("Response too short.");
        }

        if (payload[0] == 0x7F)
        {
            if (payload.Count >= 3)
            {
                return ObdIIResult.NotSupported($"NRC 0x{payload[2]:X2} for service 0x{payload[1]:X2}.");
            }

            return ObdIIResult.NotSupported("Negative response without NRC.");
        }

        var expectedMode = (byte)(requestMode | 0x40);
        if (payload[0] != expectedMode)
        {
            return ObdIIResult.Failed(
                $"Unexpected response mode 0x{payload[0]:X2} (expected 0x{expectedMode:X2}).");
        }

        var data = new byte[payload.Count - 2];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = payload[2 + i];
        }

        return ObdIIResult.Ok(new ObdIIResponse(payload[0], payload[1], data));
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _device.Dispose();
        }
    }
}
