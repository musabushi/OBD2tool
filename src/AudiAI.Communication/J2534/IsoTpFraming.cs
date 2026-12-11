using System;
using System.Collections.Generic;

namespace AudiAI.Communication.J2534;

/// <summary>Kind of ISO 15765-2 frame carried in one J2534 <c>PASSTHRU_MSG</c>.</summary>
public enum IsoTpFrameType
{
    Single,
    First,
    Consecutive,
    FlowControl
}

/// <summary>One ISO 15765-2 frame as delivered by a J2534 driver: 4-byte CAN id plus data.</summary>
public readonly record struct IsoTpFrame(int CanId, IsoTpFrameType Type, byte[] Payload, int TotalLength);

/// <summary>
/// ISO 15765-2 (CAN) framing for J2534. A J2534 ISO15765 message carries the 4-byte CAN
/// identifier in <c>Data[0..3]</c> followed by the ISO-TP frame itself; the driver neither adds
/// nor removes the identifier. These helpers are pure so they can be verified without a cable.
/// </summary>
public static class IsoTpFraming
{
    /// <summary>
    /// Physical 11-bit request id for the engine ECU. Physical addressing is used because the
    /// adapter's firmware pairs the outgoing request with the installed flow-control filter
    /// (response 0x7E8 / flow 0x7E0); a functional 0x7DF request has no matching flow filter.
    /// </summary>
    public const int ObdRequestId = 0x7E0;

    /// <summary>First and last 11-bit ECU response ids used by legislated OBD-II.</summary>
    public const int FirstObdResponseId = 0x7E8;

    public const int LastObdResponseId = 0x7EF;

    /// <summary>Largest payload that fits in one classic-CAN ISO-TP frame.</summary>
    public const int MaxSingleFramePayload = 7;

    /// <summary>
    /// Wraps a short request in a single-frame ISO-TP message on the engine ECU id (0x7E0).
    /// Padding to 8 bytes is left to the driver via <c>ISO15765_FRAME_PAD</c>.
    /// </summary>
    public static byte[] BuildRequest(ReadOnlySpan<byte> payload) => BuildRequest(payload, ObdRequestId);

    /// <summary>
    /// Wraps a short request in a single-frame ISO-TP message on <paramref name="canId"/>.
    /// The response is expected on <c>canId + 8</c> (VAG/OBD physical addressing).
    /// </summary>
    public static byte[] BuildRequest(ReadOnlySpan<byte> payload, int canId)
    {
        if (payload.Length == 0)
        {
            throw new ArgumentException("An ISO-TP request needs at least one payload byte.", nameof(payload));
        }

        if (payload.Length > MaxSingleFramePayload)
        {
            throw new ArgumentException(
                $"A request may carry at most {MaxSingleFramePayload} bytes in one frame; got {payload.Length}.",
                nameof(payload));
        }

        if (canId is < 0 or > 0x7FF)
        {
            throw new ArgumentOutOfRangeException(nameof(canId), canId, "An 11-bit CAN id is required.");
        }

        var frame = new byte[5 + payload.Length];
        frame[0] = (byte)(canId >> 24);
        frame[1] = (byte)(canId >> 16);
        frame[2] = (byte)(canId >> 8);
        frame[3] = (byte)canId;
        frame[4] = (byte)payload.Length;
        payload.CopyTo(frame.AsSpan(5));
        return frame;
    }

    /// <summary>Parses one J2534 message into its CAN id and ISO-TP frame.</summary>
    public static IsoTpFrame Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 5)
        {
            throw new FormatException($"A J2534 ISO15765 message needs at least 5 bytes; got {data.Length}.");
        }

        var canId = (data[0] << 24) | (data[1] << 16) | (data[2] << 8) | data[3];
        var pci = data[4];
        var type = (IsoTpFrameType)(pci >> 4);

        switch (type)
        {
            case IsoTpFrameType.Single:
            {
                var length = pci & 0x0F;
                if (length > data.Length - 5)
                {
                    throw new FormatException(
                        $"Single frame claims {length} payload bytes but only {data.Length - 5} are present.");
                }

                return new IsoTpFrame(canId, IsoTpFrameType.Single, data.Slice(5, length).ToArray(), length);
            }

            case IsoTpFrameType.First:
            {
                if (data.Length < 6)
                {
                    throw new FormatException("First frame is missing its length byte.");
                }

                var totalLength = ((pci & 0x0F) << 8) | data[5];
                return new IsoTpFrame(canId, IsoTpFrameType.First, data[6..].ToArray(), totalLength);
            }

            case IsoTpFrameType.Consecutive:
                return new IsoTpFrame(canId, IsoTpFrameType.Consecutive, data[5..].ToArray(), 0);

            case IsoTpFrameType.FlowControl:
                return new IsoTpFrame(canId, IsoTpFrameType.FlowControl, data[5..].ToArray(), 0);

            default:
                throw new FormatException($"Unknown ISO-TP frame type 0x{(int)type:X}.");
        }
    }

    /// <summary>True when the id belongs to the legislated OBD-II response range.</summary>
    public static bool IsObdResponseId(int canId) =>
        canId is >= FirstObdResponseId and <= LastObdResponseId;

    /// <summary>True when <paramref name="canId"/> is the expected response id (request id + 8).</summary>
    public static bool IsResponseId(int canId, int expectedResponseId) => canId == expectedResponseId;
}

/// <summary>
/// Reassembles one ISO 15765-2 message from the frames a J2534 driver delivers. A single frame
/// completes immediately; a first frame starts a multi-frame message that completes when the
/// announced length has been collected.
/// </summary>
public sealed class IsoTpMessageAssembler
{
    private readonly List<byte> _buffer = [];
    private int _expected;

    /// <summary>Feeds one frame. Returns true at most once per message, with the full payload.</summary>
    public bool TryAppend(IsoTpFrame frame, out byte[] payload)
    {
        payload = [];

        switch (frame.Type)
        {
            case IsoTpFrameType.Single:
                _buffer.Clear();
                _expected = 0;
                payload = frame.Payload;
                return true;

            case IsoTpFrameType.First:
                _buffer.Clear();
                _buffer.AddRange(frame.Payload);
                _expected = frame.TotalLength;

                if (_expected <= 0)
                {
                    throw new FormatException("First frame announced a non-positive message length.");
                }

                return Complete(out payload);

            case IsoTpFrameType.Consecutive:
                if (_expected == 0)
                {
                    return false;
                }

                _buffer.AddRange(frame.Payload);
                return Complete(out payload);

            default:
                return false;
        }
    }

    private bool Complete(out byte[] payload)
    {
        payload = [];

        if (_buffer.Count < _expected)
        {
            return false;
        }

        payload = _buffer.GetRange(0, _expected).ToArray();
        _buffer.Clear();
        _expected = 0;
        return true;
    }
}
