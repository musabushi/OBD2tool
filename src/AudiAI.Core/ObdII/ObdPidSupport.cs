namespace AudiAI.Core.ObdII;

/// <summary>
/// Bit layout of the supported-PID bitmaps (ISO 15031-5 / SAE J1979).
/// One bitmap block is four bytes, most significant bit first, and advertises
/// PIDs <c>base + 1</c> through <c>base + 0x20</c>: PID 0x00 covers 0x01-0x20,
/// PID 0x20 covers 0x21-0x40, PID 0x40 covers 0x41-0x60 and PID 0x60 covers
/// 0x61-0x80. Mode 09 uses the same layout for its PID 0x00 block (0x01-0x20).
/// </summary>
public static class ObdPidSupport
{
    /// <summary>Number of data bytes in one supported-PID bitmap block.</summary>
    public const int BitmapLength = 4;

    /// <summary>
    /// The bitmap block PID that advertises <paramref name="pid"/>: 0x00, 0x20, 0x40 or 0x60.
    /// </summary>
    public static byte BlockPidFor(byte pid) =>
        pid is >= 0x01 and <= 0x80
            ? (byte)(((pid - 1) / 0x20) * 0x20)
            : throw new ObdIIProtocolException($"PID 0x{pid:X2} is outside the supported-PID bitmap range.");

    /// <summary>
    /// True when the four-byte bitmap advertises <paramref name="pid"/>.
    /// A short or missing bitmap advertises nothing, so the caller fails closed.
    /// </summary>
    public static bool Supports(IReadOnlyList<byte>? bitmap, byte pid)
    {
        if (bitmap is null || bitmap.Count < BitmapLength || pid is < 0x01 or > 0x80)
        {
            return false;
        }

        var blockBase = BlockPidFor(pid);
        var index = pid - blockBase - 1;
        return (bitmap[index / 8] & (0x80 >> (index % 8))) != 0;
    }
}
