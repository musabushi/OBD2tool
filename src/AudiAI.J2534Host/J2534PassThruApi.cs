using System.Runtime.InteropServices;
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

    // Per SAE J2534-1, DeviceId and ChannelId are PWORD (16-bit). Use ushort for the OUT
    // parameters so the native callee's 2-byte write lands in a correctly sized slot.
    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int PassThruOpenDelegate(string name, out ushort deviceId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruCloseDelegate(uint deviceId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int PassThruConnectDelegate(uint deviceId, string protocol, uint baud, out ushort channelId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruDisconnectDelegate(uint deviceId, uint channelId);

    private const uint LOAD_WITH_ALTERED_SEARCH_PATH = 0x00000008;

    private readonly string _dllPath;
    private IntPtr _module;
    private PassThruOpenDelegate? _open;
    private PassThruCloseDelegate? _close;
    private PassThruConnectDelegate? _connect;
    private PassThruDisconnectDelegate? _disconnect;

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
        var status = _connect!((uint)deviceId, protocol, (uint)baud, out var channelId);
        ThrowIfError(status, "PassThruConnect");
        return (int)channelId;
    }

    public void Disconnect(int deviceId, int channelId)
    {
        EnsureLoaded();
        var status = _disconnect!((uint)deviceId, (uint)channelId);
        ThrowIfError(status, "PassThruDisconnect");
    }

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

        _open = GetDelegate<PassThruOpenDelegate>("PassThruOpen");
        _close = GetDelegate<PassThruCloseDelegate>("PassThruClose");
        _connect = GetDelegate<PassThruConnectDelegate>("PassThruConnect");
        _disconnect = GetDelegate<PassThruDisconnectDelegate>("PassThruDisconnect");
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
