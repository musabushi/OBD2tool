using System.Runtime.InteropServices;
using AudiAI.Core.Bridge;

namespace AudiAI.Communication.J2534;

/// <summary>
/// SAE J2534-1 native ABI used by the 32-bit host. Kept in an architecture-neutral assembly so
/// tests on a 64-bit host can verify the exact delegate shapes; nothing here loads a vendor DLL.
/// </summary>
/// <remarks>
/// J2534-1 declares device and channel identifiers as <c>unsigned long</c>, which is 32-bit on
/// Windows (LLP64). They are therefore <see cref="uint"/> here, not <see cref="ushort"/>.
/// </remarks>
public static class J2534NativeAbi
{
    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    public delegate int PassThruOpenDelegate(string? name, out uint deviceId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    public delegate int PassThruCloseDelegate(uint deviceId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    public delegate int PassThruConnectDelegate(
        uint deviceId,
        uint protocolId,
        uint flags,
        uint baudRate,
        out uint channelId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    public delegate int PassThruDisconnectDelegate(uint channelId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    public delegate int PassThruWriteMsgsDelegate(
        uint channelId,
        IntPtr data,
        uint dataSize,
        out uint numMsgs,
        uint timeout);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    public delegate int PassThruReadMsgsDelegate(
        uint channelId,
        IntPtr buffer,
        uint bufferSize,
        out uint numMsgs,
        uint timeout);

    /// <summary>Maps the bridge's protocol name to a J2534-1 ProtocolID.</summary>
    /// <remarks>
    /// Flags are not exposed by the bridge protocol yet; the host passes 0. Unknown names are
    /// rejected instead of guessing, so a future caller cannot silently use the wrong protocol.
    /// </remarks>
    public static uint MapProtocolId(string protocol)
    {
        if (string.IsNullOrWhiteSpace(protocol))
        {
            throw new PassThruException(J2534Status.NullParameter, "A protocol name is required.");
        }

        return protocol.Trim().ToUpperInvariant() switch
        {
            "J1850VPW" => 0x01,
            "J1850PWM" => 0x02,
            "ISO9141" => 0x03,
            "ISO14230" => 0x04,
            "CAN" => 0x05,
            "ISO15765" => 0x06,
            "SCI_A_ENGINE" => 0x07,
            "SCI_A_TRANS" => 0x08,
            "SCI_B_ENGINE" => 0x09,
            "SCI_B_TRANS" => 0x0A,
            _ => throw new PassThruException(
                J2534Status.InvalidProtocolId,
                $"Protocol '{protocol}' has no J2534-1 ProtocolID mapping.")
        };
    }
}
