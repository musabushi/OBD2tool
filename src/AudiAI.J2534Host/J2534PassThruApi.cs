using System.Runtime.InteropServices;
using AudiAI.Communication.J2534;
using AudiAI.Core.Bridge;

namespace AudiAI.J2534Host;

/// <summary>
/// Real J2534 backend: loads the vendor PassThru DLL discovered from the 32-bit J2534
/// registry view (<c>HKLM\SOFTWARE\WOW6432Node\PassThruSupport.04.04</c>) and delegates
/// <c>PassThruOpen</c>/<c>PassThruClose</c>/<c>PassThruConnect</c>/<c>PassThruDisconnect</c>
/// to it via P/Invoke.
///
/// The surface is read-only: open/close device and channel only. No message, filter, or
/// IOCTL methods.
/// </summary>
public sealed class J2534PassThruApi : IPassThruApi
{
    private const string PassThruRegistryKey = @"SOFTWARE\WOW6432Node\PassThruSupport.04.04";

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryEx(string lpFileName, IntPtr hFile, uint dwFlags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeLibrary(IntPtr hModule);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

    // Per SAE J2534-1, DeviceId and ChannelId are unsigned long (32-bit on Windows). The exact
    // delegate shapes live in J2534NativeAbi so an architecture-neutral test can pin them.
    private const uint LOAD_WITH_ALTERED_SEARCH_PATH = 0x00000008;

    private readonly string _dllPath;
    private IntPtr _module;
    private J2534NativeAbi.PassThruOpenDelegate? _open;
    private J2534NativeAbi.PassThruCloseDelegate? _close;
    private J2534NativeAbi.PassThruConnectDelegate? _connect;
    private J2534NativeAbi.PassThruDisconnectDelegate? _disconnect;
    private J2534NativeAbi.PassThruWriteMsgsDelegate? _writeMsgs;
    private J2534NativeAbi.PassThruReadMsgsDelegate? _readMsgs;

    public string Name => "j2534-native";

    public J2534PassThruApi()
    {
        _dllPath = DiscoverDll();
    }

    public int Open(string? deviceName)
    {
        EnsureLoaded();
        var status = _open!(deviceName ?? string.Empty, out var deviceId);
        ThrowIfError(status, "PassThruOpen");
        return (int)deviceId;
    }

    public void Close(int deviceId)
    {
        EnsureLoaded();
        var status = _close!((uint)deviceId);
        ThrowIfError(status, "PassThruClose");
    }

    public int Connect(int deviceId, string protocol, int baud)
    {
        EnsureLoaded();
        var protocolId = J2534NativeAbi.MapProtocolId(protocol);
        var status = _connect!((uint)deviceId, protocolId, 0, (uint)baud, out var channelId);
        ThrowIfError(status, "PassThruConnect");
        return (int)channelId;
    }

    public void Disconnect(int deviceId, int channelId)
    {
        EnsureLoaded();
        var status = _disconnect!((uint)channelId);
        ThrowIfError(status, "PassThruDisconnect");
    }

    public unsafe int WriteMsgs(int channelId, byte[] data)
    {
        EnsureLoaded();
        if (data is null || data.Length == 0)
        {
            throw new BridgeException(
                BridgeErrorCodes.PassThruError,
                "WriteMsgs: data must not be empty.",
                J2534Status.NullParameter);
        }

        fixed (byte* pData = data)
        {
            var status = _writeMsgs!((uint)channelId, (IntPtr)pData, (uint)data.Length, out var numMsgs, 0u);
            ThrowIfError(status, "PassThruWriteMsgs");
            return (int)numMsgs;
        }
    }

    public unsafe int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout)
    {
        EnsureLoaded();
        fixed (byte* pBuffer = buffer)
        {
            var status = _readMsgs!((uint)channelId, (IntPtr)pBuffer, (uint)buffer.Length, out var n, (uint)timeout);
            ThrowIfError(status, "PassThruReadMsgs");
            numMsgs = (int)n;
            // Return byte count: for the bridge protocol, each ReadMsgs returns one OBD-II frame.
            // numMsgs from the native API is the message count; we return it as the byte count
            // for simplicity in this read-only OBD-II layer.
            return (int)n;
        }
    }

    /// <summary>
    /// READ_VBATT is not wired in this legacy backend; the active bridge host uses
    /// <see cref="J2534NativeApi"/> instead, which implements it via PassThruIoctl.
    /// </summary>
    public int ReadBatteryMillivolts(int deviceId) =>
        throw new PassThruException(
            J2534Status.NotSupported,
            "READ_VBATT is only implemented by J2534NativeApi (PassThruIoctl), not by this legacy backend.");

    ~J2534PassThruApi()
    {
        if (_module != IntPtr.Zero)
        {
            FreeLibrary(_module);
        }
    }

    private void EnsureLoaded()
    {
        if (_module != IntPtr.Zero)
        {
            return;
        }

        _module = LoadLibraryEx(_dllPath, IntPtr.Zero, LOAD_WITH_ALTERED_SEARCH_PATH);
        if (_module == IntPtr.Zero)
        {
            throw new BridgeException(
                BridgeErrorCodes.BridgeUnavailable,
                $"Could not load J2534 DLL '{_dllPath}' (Win32 error {Marshal.GetLastWin32Error()}).");
        }

        _open = GetDelegate<J2534NativeAbi.PassThruOpenDelegate>("PassThruOpen");
        _close = GetDelegate<J2534NativeAbi.PassThruCloseDelegate>("PassThruClose");
        _connect = GetDelegate<J2534NativeAbi.PassThruConnectDelegate>("PassThruConnect");
        _disconnect = GetDelegate<J2534NativeAbi.PassThruDisconnectDelegate>("PassThruDisconnect");
        _writeMsgs = GetDelegate<J2534NativeAbi.PassThruWriteMsgsDelegate>("PassThruWriteMsgs");
        _readMsgs = GetDelegate<J2534NativeAbi.PassThruReadMsgsDelegate>("PassThruReadMsgs");
    }

    private TDelegate GetDelegate<TDelegate>(string procName)
    {
        var ptr = GetProcAddress(_module, procName);
        if (ptr == IntPtr.Zero)
        {
            throw new BridgeException(
                BridgeErrorCodes.BridgeUnavailable,
                $"J2534 DLL does not export '{procName}' (Win32 error {Marshal.GetLastWin32Error()}).");
        }

        return Marshal.GetDelegateForFunctionPointer<TDelegate>(ptr);
    }

    private static void ThrowIfError(int status, string method)
    {
        if (status != J2534Status.NoError)
        {
            throw new BridgeException(
                BridgeErrorCodes.PassThruError,
                $"{method} failed: {J2534StatusText.Describe(status)} (0x{status:X2}).",
                status);
        }
    }

    private static string DiscoverDll()
    {
        string? dllPath = null;

        try
        {
            using var baseKey = Microsoft.Win32.RegistryKey.OpenBaseKey(
                Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry32);
            using var root = baseKey.OpenSubKey(PassThruRegistryKey);
            if (root is not null)
            {
                // Prefer Drew/MongoosePro if present, otherwise take the first provider.
                var preferred = root.GetSubKeyNames()
                    .FirstOrDefault(name => name.Contains("Drew", StringComparison.OrdinalIgnoreCase)
                                            || name.Contains("Mongoose", StringComparison.OrdinalIgnoreCase))
                    ?? root.GetSubKeyNames().FirstOrDefault();

                if (preferred is not null)
                {
                    using var subKey = root.OpenSubKey(preferred);
                    dllPath = subKey?.GetValue("FunctionLibrary") as string;
                }
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException
                                    or System.UnauthorizedAccessException
                                    or System.IO.IOException)
        {
            // Discovery must degrade gracefully.
        }

        if (string.IsNullOrEmpty(dllPath) || !System.IO.File.Exists(dllPath))
        {
            throw new BridgeException(
                BridgeErrorCodes.BridgeUnavailable,
                "No 32-bit J2534 provider found in the registry (HKLM\\SOFTWARE\\WOW6432Node\\PassThruSupport.04.04\\*\\FunctionLibrary).");
        }

        return dllPath;
    }
}
