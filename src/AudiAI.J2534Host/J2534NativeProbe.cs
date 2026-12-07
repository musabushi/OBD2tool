using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace AudiAI.J2534Host;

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
    private delegate int PassThruOpenDelegate(string name, out ushort deviceId);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PassThruCloseDelegate(uint deviceId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryEx(string lpFileName, IntPtr hFile, uint dwFlags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeLibrary(IntPtr hModule);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

    private const uint LOAD_WITH_ALTERED_SEARCH_PATH = 0x00000008;

    public static int Run(string dllPath, bool allowOpen)
    {
        Console.WriteLine("AudiAI.J2534Host --probe");
        Console.WriteLine($"  process          : {RuntimeInformation.ProcessArchitecture} (32-bit: {Environment.Is64BitProcess == false})");
        Console.WriteLine($"  dll              : {dllPath}");

        if (!System.IO.File.Exists(dllPath))
        {
            Console.WriteLine("  result           : FILE MISSING");
            return 1;
        }

        IntPtr module;
        try
        {
            module = LoadLibraryEx(dllPath, IntPtr.Zero, LOAD_WITH_ALTERED_SEARCH_PATH);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException)
        {
            Console.WriteLine($"  result           : LOAD FAILED - {ex.GetType().Name}");
            return 1;
        }

        if (module == IntPtr.Zero)
        {
            Console.WriteLine($"  result           : LOAD FAILED - Win32 error {Marshal.GetLastWin32Error()}");
            return 1;
        }

        Console.WriteLine("  LoadLibrary      : OK");

        var missing = CoreExports
            .Where(name => GetProcAddress(module, name) == IntPtr.Zero)
            .ToList();

        Console.WriteLine(missing.Count == 0
            ? "  exports          : all core J2534 functions present"
            : "  exports          : MISSING - " + string.Join(", ", missing));

        if (!allowOpen)
        {
            Console.WriteLine("  PassThruOpen     : skipped (--no-open)");
            FreeLibrary(module);
            return missing.Count == 0 ? 0 : 1;
        }

        var openPtr = GetProcAddress(module, "PassThruOpen");
        if (openPtr == IntPtr.Zero)
        {
            Console.WriteLine("  result           : PassThruOpen export missing");
            FreeLibrary(module);
            return 1;
        }

        var open = Marshal.GetDelegateForFunctionPointer<PassThruOpenDelegate>(openPtr);
        var status = open(string.Empty, out var deviceId);
        Console.WriteLine($"  PassThruOpen     : {status} [{status:X2}] deviceId={deviceId}");

        if (status == 0)
        {
            var closePtr = GetProcAddress(module, "PassThruClose");
            if (closePtr != IntPtr.Zero)
            {
                var close = Marshal.GetDelegateForFunctionPointer<PassThruCloseDelegate>(closePtr);
                var closeStatus = close(deviceId);
                Console.WriteLine($"  PassThruClose    : {closeStatus} [{closeStatus:X2}]");
            }
            FreeLibrary(module);
            Console.WriteLine("  result           : ADAPTER PRESENT (no channel opened)");
            return missing.Count == 0 ? 0 : 1;
        }

        var errorPtr = GetProcAddress(module, "PassThruGetLastError");
        if (errorPtr == IntPtr.Zero)
        {
            FreeLibrary(module);
            Console.WriteLine("  result           : NO ADAPTER REACHABLE (driver loaded correctly)");
            return 0;
        }

        var getLastError = Marshal.GetDelegateForFunctionPointer<PassThruGetLastErrorDelegate>(errorPtr);
        var buffer = new byte[256];
        getLastError(buffer);
        var message = Encoding.ASCII.GetString(buffer).Split('\0')[0];
        if (message.Length > 0)
        {
            Console.WriteLine($"  vendor message   : {message}");
        }

        FreeLibrary(module);
        Console.WriteLine("  result           : NO ADAPTER REACHABLE (driver loaded correctly)");
        return 0;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int PassThruGetLastErrorDelegate(byte[] description);
}
