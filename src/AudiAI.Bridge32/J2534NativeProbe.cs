using System.Runtime.InteropServices;
using System.Text;

namespace AudiAI.Bridge32;

/// <summary>
/// Verifies a vendor J2534 driver from a genuine 32-bit process: loads the DLL, checks the
/// documented PassThru exports and optionally opens/closes the device.
///
/// It never connects a channel, never writes a message and never sends anything to a vehicle.
/// Opening a device only asks the driver whether an adapter is present.
/// </summary>
internal static class J2534NativeProbe
{
    private static readonly string[] CoreExports =
    [
        "PassThruOpen",
        "PassThruClose",
        "PassThruConnect",
        "PassThruDisconnect",
        "PassThruReadMsgs",
        "PassThruWriteMsgs",
        "PassThruStartMsgFilter",
        "PassThruIoctl",
        "PassThruGetLastError"
    ];

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int PassThruOpenDelegate(IntPtr name, out uint deviceId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruCloseDelegate(uint deviceId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int PassThruGetLastErrorDelegate(byte[] description);

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetDllDirectory(string path);

    public static int Run(string dllPath, bool allowOpen)
    {
        Console.WriteLine("AudiAI.Bridge32 --probe");
        Console.WriteLine($"  process          : {RuntimeInformation.ProcessArchitecture} (32-bit: {Environment.Is64BitProcess == false})");
        Console.WriteLine($"  dll              : {dllPath}");

        if (!File.Exists(dllPath))
        {
            Console.WriteLine("  result           : FILE MISSING");
            return 1;
        }

        SetDllDirectory(Path.GetDirectoryName(dllPath)!);

        IntPtr module;
        try
        {
            module = NativeLibrary.Load(dllPath);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or FileLoadException)
        {
            Console.WriteLine($"  result           : LOAD FAILED - {ex.GetType().Name}");
            return 1;
        }

        Console.WriteLine("  LoadLibrary      : OK");

        var missing = CoreExports
            .Where(name => !NativeLibrary.TryGetExport(module, name, out _))
            .ToList();

        Console.WriteLine(missing.Count == 0
            ? "  exports          : all core J2534 functions present"
            : "  exports          : MISSING - " + string.Join(", ", missing));

        if (!allowOpen)
        {
            Console.WriteLine("  PassThruOpen     : skipped (--no-open or adapter software running)");
            return missing.Count == 0 ? 0 : 1;
        }

        var open = NativeLibrary.TryGetExport(module, "PassThruOpen", out var openPtr)
            ? Marshal.GetDelegateForFunctionPointer<PassThruOpenDelegate>(openPtr)
            : null;

        if (open is null)
        {
            Console.WriteLine("  result           : PassThruOpen export missing");
            return 1;
        }

        var status = open(IntPtr.Zero, out var deviceId);
        Console.WriteLine($"  PassThruOpen     : {status} [{ErrorCode(status)}] deviceId={deviceId}");

        if (status == 0)
        {
            if (NativeLibrary.TryGetExport(module, "PassThruClose", out var closePtr))
            {
                var close = Marshal.GetDelegateForFunctionPointer<PassThruCloseDelegate>(closePtr);
                var closeStatus = close(deviceId);
                Console.WriteLine($"  PassThruClose    : {closeStatus} [{ErrorCode(closeStatus)}]");
            }

            Console.WriteLine("  result           : ADAPTER PRESENT (no channel opened)");
            return 0;
        }

        if (NativeLibrary.TryGetExport(module, "PassThruGetLastError", out var errorPtr))
        {
            var getLastError = Marshal.GetDelegateForFunctionPointer<PassThruGetLastErrorDelegate>(errorPtr);
            var buffer = new byte[256];
            getLastError(buffer);
            var message = Encoding.ASCII.GetString(buffer).Split('\0')[0];
            if (message.Length > 0)
            {
                Console.WriteLine($"  vendor message   : {message}");
            }
        }

        Console.WriteLine("  result           : NO ADAPTER REACHABLE (driver loaded correctly)");
        return 0;
    }

    /// <summary>Documented SAE J2534-1 return codes.</summary>
    private static string ErrorCode(int code) => code switch
    {
        0x00 => "STATUS_NOERROR",
        0x01 => "ERR_NOT_SUPPORTED",
        0x02 => "ERR_INVALID_CHANNEL_ID",
        0x03 => "ERR_INVALID_PROTOCOL_ID",
        0x04 => "ERR_NULL_PARAMETER",
        0x05 => "ERR_INVALID_IOCTL_VALUE",
        0x06 => "ERR_INVALID_FLAGS",
        0x07 => "ERR_FAILED",
        0x08 => "ERR_DEVICE_NOT_CONNECTED",
        0x09 => "ERR_TIMEOUT",
        0x0A => "ERR_INVALID_MSG",
        0x0B => "ERR_INVALID_TIME_INTERVAL",
        0x0C => "ERR_EXCEEDED_LIMIT",
        0x0D => "ERR_INVALID_MSG_ID",
        0x0E => "ERR_DEVICE_IN_USE",
        0x0F => "ERR_INVALID_IOCTL_ID",
        0x10 => "ERR_BUFFER_EMPTY",
        0x11 => "ERR_BUFFER_FULL",
        0x12 => "ERR_BUFFER_OVERFLOW",
        0x13 => "ERR_PIN_INVALID",
        0x14 => "ERR_CHANNEL_IN_USE",
        0x15 => "ERR_MSG_PROTOCOL_ID",
        0x16 => "ERR_INVALID_FILTER_ID",
        0x17 => "ERR_NO_FLOW_CONTROL",
        0x18 => "ERR_NOT_UNIQUE",
        0x19 => "ERR_INVALID_BAUDRATE",
        0x1A => "ERR_INVALID_DEVICE_ID",
        _ => $"UNKNOWN(0x{code:X2})"
    };
}
