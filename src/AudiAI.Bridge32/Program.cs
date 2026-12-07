using System.Runtime.InteropServices;
using System.Text;

namespace AudiAI.Bridge32;

/// <summary>
/// 32-bit helper process for J2534 drivers. Phase 1 proves the host is 32-bit; the probe mode
/// verifies an installed vendor driver without sending anything to a vehicle. The full
/// load-connect-read protocol is implemented in Phase 3.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length >= 2 && args[0].Equals("--probe", StringComparison.OrdinalIgnoreCase))
        {
            var allowOpen = !args.Contains("--no-open", StringComparer.OrdinalIgnoreCase);
            return J2534NativeProbe.Run(args[1], allowOpen);
        }

        if (args.Length > 0 && !args.Contains("--selftest", StringComparer.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("Användning:");
            Console.Error.WriteLine("  AudiAI.Bridge32 --selftest");
            Console.Error.WriteLine("  AudiAI.Bridge32 --probe <j2534-dll> [--no-open]");
            return 2;
        }

        var is32Bit = RuntimeInformation.ProcessArchitecture == Architecture.X86;

        Console.WriteLine("AudiAI.Bridge32 selftest");
        Console.WriteLine($"  ProcessArchitecture : {RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine($"  Is32BitProcess      : {is32Bit}");
        Console.WriteLine($"  Framework           : {RuntimeInformation.FrameworkDescription}");
        Console.WriteLine("  J2534-anrop         : inga (använd --probe för att verifiera en drivrutin)");

        return is32Bit ? 0 : 1;
    }
}
