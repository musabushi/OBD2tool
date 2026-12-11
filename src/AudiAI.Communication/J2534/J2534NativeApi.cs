using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using AudiAI.Core.Bridge;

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
    private const uint ErrBufferEmpty = 0x10;
    private const uint ReadVbatt = 0x03;

    // RxStatus bits that mark a message as our own transmission rather than an ECU answer.
    private const uint TxMsgType = 0x01;
    private const uint TxIndication = 0x08;

    private IntPtr _module;
    private readonly string _dllPath;
    private uint _protocolId = Iso15765;

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int PassThruOpenDelegate(string? name, out uint deviceId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruCloseDelegate(uint deviceId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruConnectDelegate(
        uint deviceId,
        uint protocolId,
        uint flags,
        uint baudRate,
        out uint channelId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruDisconnectDelegate(uint channelId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruWriteMsgsDelegate(
        uint channelId,
        ref PassthruMsg msg,
        ref uint numMsgs,
        uint timeout);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruReadMsgsDelegate(
        uint channelId,
        ref PassthruMsg msg,
        ref uint numMsgs,
        uint timeout);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruStartMsgFilterDelegate(
        uint channelId,
        uint filterType,
        ref PassthruMsg mask,
        ref PassthruMsg pattern,
        ref PassthruMsg flowControl,
        out uint filterId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruStopMsgFilterDelegate(uint channelId, uint filterId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruIoctlDelegate(uint channelId, uint ioctlId, IntPtr input, IntPtr output);

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int PassThruGetLastErrorDelegate(byte[] description);

    private readonly PassThruOpenDelegate _open;
    private readonly PassThruCloseDelegate _close;
    private readonly PassThruConnectDelegate _connect;
    private readonly PassThruDisconnectDelegate _disconnect;
    private readonly PassThruWriteMsgsDelegate _writeMsgs;
    private readonly PassThruReadMsgsDelegate _readMsgs;
    private readonly PassThruStartMsgFilterDelegate _startMsgFilter;
    private readonly PassThruStopMsgFilterDelegate _stopMsgFilter;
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
        _stopMsgFilter = LoadDelegate<PassThruStopMsgFilterDelegate>("PassThruStopMsgFilter");
        _ioctl = LoadDelegate<PassThruIoctlDelegate>("PassThruIoctl");
        _getLastError = LoadDelegate<PassThruGetLastErrorDelegate>("PassThruGetLastError");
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

        _protocolId = protocolId;

        if (protocolId == Iso15765)
        {
            InstallFlowControlFilter(channelId, IsoTpFraming.ObdRequestId);
            _flowControlFilters.Add(((int)channelId, IsoTpFraming.ObdRequestId));
        }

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

        // A J2534 ISO15765 message carries the 4-byte CAN id followed by the ISO-TP frame.
        // The bridge protocol sends the bare payload, so the framing is added here. Each
        // request id needs its own flow-control filter (response canId+8, flow canId).
        var message = _protocolId == Iso15765 ? IsoTpFraming.BuildRequest(data, canId) : data;

        if (_protocolId == Iso15765 && _flowControlFilters.Add((channelId, canId)))
        {
            InstallFlowControlFilter((uint)channelId, canId);
        }

        var msg = NewMessage(_protocolId);
        msg.DataSize = (uint)message.Length;
        Array.Copy(message, msg.Data, message.Length);

        uint num = 1;
        var status = _writeMsgs((uint)channelId, ref msg, ref num, 5000);
        if (status != 0)
        {
            throw new PassThruException(status, $"PassThruWriteMsgs failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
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

        var assembler = new IsoTpMessageAssembler();

        while (true)
        {
            var msg = NewMessage(_protocolId);
            uint num = 1;
            var status = _readMsgs((uint)channelId, ref msg, ref num, (uint)timeout);

            // The bridge treats the return value as a byte count, so "nothing yet" must be 0.
            if (status == (int)ErrBufferEmpty || status == (int)J2534Status.Timeout || num == 0)
            {
                return 0;
            }

            if (status != 0)
            {
                throw new PassThruException(status, $"PassThruReadMsgs failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
            }

            if (msg.DataSize == 0)
            {
                continue;
            }

            // Skip the driver's loopback of our own request.
            if ((msg.RxStatus & (TxMsgType | TxIndication)) != 0)
            {
                continue;
            }

            if (_protocolId != Iso15765)
            {
                var rawCount = (int)Math.Min(msg.DataSize, (uint)buffer.Length);
                Array.Copy(msg.Data, buffer, rawCount);
                numMsgs = 1;
                return rawCount;
            }

            IsoTpFrame frame;
            try
            {
                frame = IsoTpFraming.Parse(msg.Data.AsSpan(0, (int)msg.DataSize));
            }
            catch (FormatException)
            {
                // Not an ISO-TP frame (bus noise or a duplicate of our own request); ignore it.
                continue;
            }

            var matchesResponse = expectedResponseCanId is { } expected
                ? IsoTpFraming.IsResponseId(frame.CanId, expected)
                : IsoTpFraming.IsObdResponseId(frame.CanId);
            if (!matchesResponse)
            {
                continue;
            }

            if (!assembler.TryAppend(frame, out var payload))
            {
                continue;
            }

            if (payload.Length == 0)
            {
                continue;
            }

            var count = Math.Min(payload.Length, buffer.Length);
            Array.Copy(payload, buffer, count);
            numMsgs = 1;
            return count;
        }
    }

    private void InstallFlowControlFilter(uint channelId, int requestCanId)
    {
        var responseCanId = requestCanId + 8;

        var mask = NewMessage(Iso15765);
        mask.DataSize = 4;
        mask.Data[0] = 0xFF;
        mask.Data[1] = 0xFF;
        mask.Data[2] = 0xF8;
        mask.Data[3] = 0x00;

        var pattern = NewMessage(Iso15765);
        pattern.DataSize = 4;
        pattern.Data[0] = (byte)(responseCanId >> 24);
        pattern.Data[1] = (byte)(responseCanId >> 16);
        pattern.Data[2] = (byte)(responseCanId >> 8);
        pattern.Data[3] = (byte)responseCanId;

        var flow = NewMessage(Iso15765);
        flow.DataSize = 4;
        flow.Data[0] = (byte)(requestCanId >> 24);
        flow.Data[1] = (byte)(requestCanId >> 16);
        flow.Data[2] = (byte)(requestCanId >> 8);
        flow.Data[3] = (byte)requestCanId;

        var status = _startMsgFilter(channelId, FlowControlFilter, ref mask, ref pattern, ref flow, out _);
        if (status != 0)
        {
            throw new PassThruException(status, $"PassThruStartMsgFilter failed: {J2534StatusText.Describe(status)} — {LastErrorText()}");
        }
    }

    private static PassthruMsg NewMessage(uint protocolId) => new()
    {
        ProtocolID = protocolId,
        TxFlags = Iso15765FramePad,
        Data = new byte[4128]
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
    private struct PassthruMsg
    {
        public uint ProtocolID;
        public uint RxStatus;
        public uint TxFlags;
        public uint Timestamp;
        public uint DataSize;
        public uint ExtraDataIndex;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4128)]
        public byte[] Data;
    }
}
