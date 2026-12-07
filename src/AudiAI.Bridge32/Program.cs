using System.Runtime.InteropServices;
using System.Text;

namespace AudiAI.Bridge32;

/// <summary>
/// 32-bit helper process for J2534 drivers. In Phase 1 it only proves that the host itself is
/// 32-bit and reachable; it loads no vendor DLL and performs no vehicle communication.
/// The stdin/stdout JSON protocol is added in Phase 3 together with PassThruOpen.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        var is32Bit = RuntimeInformation.ProcessArchitecture == Architecture.X86;
        var selfTest = args.Length == 0 || args.Contains("--selftest", StringComparer.OrdinalIgnoreCase);

        if (!selfTest)
        {
            Console.Error.WriteLine("Endast --selftest stöds i fas 1.");
            return 2;
        }

        Console.WriteLine("AudiAI.Bridge32 selftest");
        Console.WriteLine($"  ProcessArchitecture : {RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine($"  Is32BitProcess      : {is32Bit}");
        Console.WriteLine($"  Framework           : {RuntimeInformation.FrameworkDescription}");
        Console.WriteLine("  J2534-anrop         : inga (fas 3)");

        return is32Bit ? 0 : 1;
    }
}
