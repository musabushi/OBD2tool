using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using AudiAI.Core.Bridge;
using static AudiAI.Communication.J2534.J2534NativeAbi;

namespace AudiAI.Communication.J2534;

/// <summary>
/// Native J2534-1 implementation that wraps a vendor PassThru DLL (e.g. monpj432.dll).
/// This is the real backend used by the 32-bit host when <c>--j2534</c> is specified.
/// </summary>
public sealed class J2534NativeApi : IPassThruApi, IDisposable
{
    private const uint Iso15765 = 0x06;
    private const uint Iso15765FramePad = 0x40;
    private const uint FlowControlFilter = 0x03;
    private const uint ReadVbatt = 0x03;
    private const int CanIdSize = sizeof(uint);
    private const int MaxIso15765PayloadSize = 4095;
    private const int NativeBufferSize = 4128;
    private const int ResponseCanIdOffset = 8; // Existing bridge contract for supported physical pairs.

    private const uint TxMsgType = 0x01;
    private const uint StartOfMessage = 0x02;
    private const uint TxIndication = 0x08;
    private const uint Iso15765PaddingError = 0x10;
    private const uint Iso15765ExtendedAddress = 0x80;
    private const uint Can29BitId = 0x100;

    private IntPtr _module;
    private readonly string _dllPath;
    private uint _protocolId = Iso15765;

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int PassThruWriteMsgsDelegate(
        uint channelId,
        ref PassthruMsg msg,
        ref uint numMsgs,
        uint timeout);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int PassThruReadMsgsDelegate(
        uint channelId,
        ref PassthruMsg msg,
        ref uint numMsgs,
        uint timeout);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int PassThruStartMsgFilterDelegate(
        uint channelId,
        uint filterType,
        ref PassthruMsg mask,
        ref PassthruMsg pattern,
        ref PassthruMsg flowControl,
        out uint filterId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruStopMsgFilterDelegate(uint channelId, uint filterId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int PassThruIoctlDelegate(uint channelId, uint ioctlId, IntPtr input, IntPtr output);

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    internal delegate int PassThruGetLastErrorDelegate(byte[] description);

    private readonly PassThruOpenDelegate _open;
    private readonly PassThruCloseDelegate _close;
    private readonly PassThruConnectDelegate _connect;
    private readonly PassThruDisconnectDelegate _disconnect;
    private readonly PassThruWriteMsgsDelegate _writeMsgs;
    private readonly PassThruReadMsgsDelegate _readMsgs;
    private readonly PassThruStartMsgFilterDelegate _startMsgFilter;
    private readonly PassThruIoctlDelegate _ioctl;
    private readonly PassThruGetLastErrorDelegate _getLastError;
    private readonly HashSet<(int ChannelId, int RequestCanId)> _flowControlFilters = [];

    public J2534NativeApi(string dllPath)
    {
        if (!File.Exists(dllPath))
        {
            throw new FileNotFoundException($"J2534 DLL not found: {dllPath}");
        }

        _dllPath = dllPath;
        var dir = Path.GetDirectoryName(dllPath)!;
        SetDllDirectory(dir);

        try
        {
            _module = NativeLibrary.Load(dllPath);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or FileLoadException)
        {
            throw new PassThruException((int)J2534Status.DriverNotLoaded, $"Failed to load J2534 DLL: {ex.Message}");
        }

        _open = LoadDelegate<PassThruOpenDelegate>("PassThruOpen");
        _close = LoadDelegate<PassThruCloseDelegate>("PassThruClose");
        _connect = LoadDelegate<PassThruConnectDelegate>("PassThruConnect");
        _disconnect = LoadDelegate<PassThruDisconnectDelegate>("PassThruDisconnect");
        _writeMsgs = LoadDelegate<PassThruWriteMsgsDelegate>("PassThruWriteMsgs");
        _readMsgs = LoadDelegate<PassThruReadMsgsDelegate>("PassThruReadMsgs");
        _startMsgFilter = LoadDelegate<PassThruStartMsgFilterDelegate>("PassThruStartMsgFilter");
        _ = LoadDelegate<PassThruStopMsgFilterDelegate>("PassThruStopMsgFilter");
        _ioctl = LoadDelegate<PassThruIoctlDelegate>("PassThruIoctl");
        _getLastError = LoadDelegate<PassThruGetLastErrorDelegate>("PassThruGetLastError");
    }

    internal J2534NativeApi(
        PassThruOpenDelegate open,
        PassThruCloseDelegate close,
        PassThruConnectDelegate connect,
        PassThruDisconnectDelegate disconnect,
        PassThruWriteMsgsDelegate writeMsgs,
        PassThruReadMsgsDelegate readMsgs,
        PassThruStartMsgFilterDelegate startMsgFilter,
        PassThruIoctlDelegate ioctl,
        PassThruGetLastErrorDelegate getLastError)
    {
        _dllPath = "test-driver";
        _open = open;
        _close = close;
        _connect = connect;
        _disconnect = disconnect;
        _writeMsgs = writeMsgs;
        _readMsgs = readMsgs;
        _startMsgFilter = startMsgFilter;
        _ioctl = ioctl;
        _getLastError = getLastError;
    }

    private T LoadDelegate<T>(string name) where T : Delegate
    {
        if (!NativeLibrary.TryGetExport(_module, name, out var ptr))
        {
            throw new PassThruException((int)J2534Status.InternalError, $"Required export '{name}' not found in J2534 DLL");
        }
        return Marshal.GetDelegateForFunctionPointer<T>(ptr);
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetDllDirectory(string path);

    public string Name => $"j2534-native:{Path.GetFileName(_dllPath)}";

    public int Open(string? deviceName)
    {
        var status = _open(deviceName, out var deviceId);
        if (status != 0)
        {
            throw new PassThruException(status, $"PassThruOpen failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
        }
        return (int)deviceId;
    }

    public void Close(int deviceId)
    {
        var status = _close((uint)deviceId);
        if (status != 0)
        {
            throw new PassThruException(status, $"PassThruClose failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
        }
    }

    public int Connect(int deviceId, string protocol, int baud)
    {
        var protocolId = J2534NativeAbi.MapProtocolId(protocol);
        var status = _connect((uint)deviceId, protocolId, 0, (uint)baud, out var channelId);
        if (status != 0)
        {
            throw new PassThruException(status, $"PassThruConnect failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
        }

        if (protocolId == Iso15765)
        {
            try
            {
                InstallFlowControlFilter(channelId, IsoTpFraming.ObdRequestId);
            }
            catch (PassThruException error)
            {
                var disconnectStatus = _disconnect(channelId);
                if (disconnectStatus != 0)
                {
                    throw new PassThruException(error.Status,
                        $"{error.Message} PassThruDisconnect during cleanup failed (0x{disconnectStatus:X2}): {LastErrorText()}");
                }

                throw;
            }

            _flowControlFilters.Add(((int)channelId, IsoTpFraming.ObdRequestId));
        }

        _protocolId = protocolId;
        return (int)channelId;
    }

    public void Disconnect(int deviceId, int channelId)
    {
        var status = _disconnect((uint)channelId);
        if (status != 0)
        {
            throw new PassThruException(status, $"PassThruDisconnect failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
        }

        _flowControlFilters.RemoveWhere(entry => entry.ChannelId == channelId);
    }

    /// <summary>
    /// Reads the vehicle battery voltage from the OBD connector (READ_VBATT, 0x03). This is a
    /// read-only measurement used to tell "no power on the diagnostic connector" apart from a
    /// bus problem. Returns millivolts as reported by the driver.
    /// </summary>
    public int ReadBatteryMillivolts(int deviceId)
    {
        var output = Marshal.AllocHGlobal(sizeof(int));
        try
        {
            // Drew's driver resolves READ_VBATT against the device id, not the channel id.
            var status = _ioctl((uint)deviceId, ReadVbatt, IntPtr.Zero, output);
            if (status != 0)
            {
                throw new PassThruException(status, $"PassThruIoctl(READ_VBATT) failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
            }

            return Marshal.ReadInt32(output);
        }
        finally
        {
            Marshal.FreeHGlobal(output);
        }
    }

    public int WriteMsgs(int channelId, byte[] data) => WriteMsgs(channelId, data, IsoTpFraming.ObdRequestId);

    public int WriteMsgs(int channelId, byte[] data, int canId)
    {
        if (data is null || data.Length == 0)
        {
            throw new PassThruException((int)J2534Status.NullParameter, "Request data must not be empty.");
        }

        var msg = NewMessage(_protocolId);
        var payloadOffset = 0;
        if (_protocolId == Iso15765)
        {
            if (canId is < 0 or > 0x7FF - ResponseCanIdOffset || data.Length > MaxIso15765PayloadSize)
            {
                throw new PassThruException(J2534Status.Failed, "Request exceeds the supported physical ISO15765 address or payload range.");
            }

            var filter = (channelId, canId);
            if (!_flowControlFilters.Contains(filter))
            {
                InstallFlowControlFilter((uint)channelId, canId);
                _flowControlFilters.Add(filter);
            }

            // J2534 takes a CAN ID followed by diagnostic data. The driver owns ISO-TP PCI and segmentation.
            BinaryPrimitives.WriteUInt32BigEndian(msg.Data, (uint)canId);
            msg.TxFlags = Iso15765FramePad;
            payloadOffset = CanIdSize;
        }
        else if (data.Length > msg.Data.Length)
        {
            throw new PassThruException(J2534Status.Failed, "Request exceeds the J2534 message buffer.");
        }

        msg.DataSize = (uint)(data.Length + payloadOffset);
        data.CopyTo(msg.Data, payloadOffset);

        uint num = 1;
        var status = _writeMsgs((uint)channelId, ref msg, ref num, 5000);
        if (status != 0)
        {
            throw new PassThruException(status, $"PassThruWriteMsgs failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
        }
        if (num != 1)
        {
            throw new PassThruException(J2534Status.Failed, $"PassThruWriteMsgs reported {num} messages written instead of one.");
        }

        return data.Length;
    }

    public int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout) =>
        ReadMsgs(channelId, buffer, out numMsgs, timeout, expectedResponseCanId: null);

    public int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout, int expectedResponseCanId) =>
        ReadMsgs(channelId, buffer, out numMsgs, timeout, (int?)expectedResponseCanId);

    private int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout, int? expectedResponseCanId)
    {
        numMsgs = 0;
        if (buffer is null || buffer.Length == 0)
        {
            return 0;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(timeout);
        var stopwatch = Stopwatch.StartNew();
        long remaining = timeout;
        var responseCanId = expectedResponseCanId ?? IsoTpFraming.FirstObdResponseId;
        do
        {
            var msg = NewMessage(_protocolId);
            uint num = 1;
            var status = _readMsgs((uint)channelId, ref msg, ref num, (uint)remaining);

            // The bridge treats the return value as a byte count, so "nothing yet" must be 0.
            if (status is J2534Status.BufferEmpty or J2534Status.Timeout)
            {
                return 0;
            }

            if (status != 0)
            {
                throw new PassThruException(status, $"PassThruReadMsgs failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
            }

            if (num == 0)
            {
                return 0;
            }
            if (num != 1)
            {
                throw new PassThruException(J2534Status.Failed, $"PassThruReadMsgs reported {num} messages in a one-message buffer.");
            }
            if ((msg.RxStatus & (TxMsgType | TxIndication)) != 0 || msg.ProtocolID != _protocolId)
            {
                continue;
            }

            if (_protocolId != Iso15765)
            {
                if (msg.DataSize == 0)
                {
                    continue;
                }

                var rawCount = (int)Math.Min(msg.DataSize, (uint)buffer.Length);
                Array.Copy(msg.Data, buffer, rawCount);
                numMsgs = 1;
                return rawCount;
            }
            if ((msg.RxStatus & (StartOfMessage | Iso15765PaddingError | Iso15765ExtendedAddress | Can29BitId)) != 0)
            {
                continue;
            }
            if (msg.DataSize is < CanIdSize or > CanIdSize + MaxIso15765PayloadSize)
            {
                throw new PassThruException(J2534Status.Failed, "PassThruReadMsgs returned an invalid ISO15765 message size.");
            }
            if (BinaryPrimitives.ReadUInt32BigEndian(msg.Data) != responseCanId)
            {
                continue;
            }
            if (msg.ExtraDataIndex <= CanIdSize || msg.ExtraDataIndex > msg.DataSize)
            {
                throw new PassThruException(J2534Status.Failed, "PassThruReadMsgs returned an invalid diagnostic payload boundary.");
            }

            var count = (int)msg.ExtraDataIndex - CanIdSize;
            if (count > buffer.Length)
            {
                throw new PassThruException(J2534Status.Failed, "The receive buffer is too small for the ISO15765 diagnostic payload.");
            }

            msg.Data.AsSpan(CanIdSize, count).CopyTo(buffer);
            numMsgs = 1;
            return count;
        }
        while ((remaining = timeout - stopwatch.ElapsedMilliseconds) > 0);

        return 0;
    }

    private void InstallFlowControlFilter(uint channelId, int requestCanId)
    {
        var mask = NewFilterMessage(uint.MaxValue);
        var pattern = NewFilterMessage((uint)(requestCanId + ResponseCanIdOffset));
        var flow = NewFilterMessage((uint)requestCanId);

        var status = _startMsgFilter(channelId, FlowControlFilter, ref mask, ref pattern, ref flow, out _);
        if (status != 0)
        {
            throw new PassThruException(status, $"PassThruStartMsgFilter failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
        }
    }

    private static PassthruMsg NewFilterMessage(uint header)
    {
        var msg = NewMessage(Iso15765);
        msg.DataSize = CanIdSize;
        msg.TxFlags = Iso15765FramePad;
        BinaryPrimitives.WriteUInt32BigEndian(msg.Data, header);
        return msg;
    }

    private static PassthruMsg NewMessage(uint protocolId) => new()
    {
        ProtocolID = protocolId,
        Data = new byte[NativeBufferSize]
    };

    private string LastErrorText()
    {
        try
        {
            var buffer = new byte[256];
            _getLastError(buffer);
            var text = Encoding.ASCII.GetString(buffer);
            var zero = text.IndexOf('\0');
            return zero >= 0 ? text[..zero] : text;
        }
        catch
        {
            return string.Empty;
        }
    }

    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_module != IntPtr.Zero)
        {
            NativeLibrary.Free(_module);
            _module = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PassthruMsg
    {
        public uint ProtocolID;
        public uint RxStatus;
        public uint TxFlags;
        public uint Timestamp;
        public uint DataSize;
        public uint ExtraDataIndex;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = NativeBufferSize)]
        public byte[] Data;
    }
}
