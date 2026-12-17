using System.Runtime.InteropServices;
using System.Text;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.ObdII;
using AudiAI.Core.ObdII;

namespace AudiAI.Bridge32;

/// <summary>
/// 32-bit helper process for J2534 drivers. It hosts the line protocol used by the 64-bit
/// application and can verify an installed vendor driver without sending anything to a vehicle.
/// </summary>
internal static class Program
{
    private const int NativeBackendNotImplemented = 3;

    private static async Task<int> Main(string[] args)
    {
        Console.InputEncoding = new UTF8Encoding(false);
        Console.OutputEncoding = new UTF8Encoding(false);

        if (args.Length == 0 || args.Contains("--selftest", StringComparer.OrdinalIgnoreCase))
        {
            return SelfTest();
        }

        switch (args[0].ToLowerInvariant())
        {
            case "--probe" when args.Length >= 2:
                var allowOpen = !args.Contains("--no-open", StringComparer.OrdinalIgnoreCase);
                return J2534NativeProbe.Run(args[1], allowOpen);

            case "--bridge":
                var simulate = args.Contains("--simulate", StringComparer.OrdinalIgnoreCase);
                if (!TryParseQualificationContext(args, out var qualificationContext))
                {
                    return 2;
                }

                return await RunBridgeAsync(simulate, qualificationContext).ConfigureAwait(false);

            default:
                Usage();
                return 2;
        }
    }

    private static int SelfTest()
    {
        var is32Bit = RuntimeInformation.ProcessArchitecture == Architecture.X86;

        Console.WriteLine("AudiAI.Bridge32 selftest");
        Console.WriteLine($"  ProcessArchitecture : {RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine($"  Is32BitProcess      : {is32Bit}");
        Console.WriteLine($"  Framework           : {RuntimeInformation.FrameworkDescription}");
        Console.WriteLine("  J2534-anrop         : inga (använd --probe eller --bridge)");

        return is32Bit ? 0 : 1;
    }

    private static async Task<int> RunBridgeAsync(bool simulate, ObdQualificationContext qualificationContext)
    {
        if (!simulate)
        {
            Console.Error.WriteLine("Den inbyggda J2534-backenden är inte implementerad ännu (fas 3, steg 3).");
            Console.Error.WriteLine("Kör med --bridge --simulate för att använda simulatorn.");
            return NativeBackendNotImplemented;
        }

        var server = new BridgeServer(
            new SimulatedPassThru(),
            Console.In,
            Console.Out,
            message => Console.Error.WriteLine(message),
            qualificationContext);

        await server.RunAsync().ConfigureAwait(false);
        return 0;
    }

    private static bool TryParseQualificationContext(string[] args, out ObdQualificationContext context)
    {
        try
        {
            var policy = ObdQualificationPolicy.FromArgs(args);
            if (policy.IsActive && policy.Mode != ObdQualificationMode.J2534)
            {
                throw new NotSupportedException(
                    $"Bridge32 kan inte köra kvalificeringsscenarier för transporten {policy.Mode}. " +
                    "HW10-HW12 kräver --qualify-obd2-j2534.");
            }

            context = policy.IsActive
                ? ObdQualificationContext.CreateTransport(policy.Mode, policy.Scenario)
                : ObdQualificationContext.None;
            return true;
        }
        catch (NotSupportedException ex)
        {
            Console.Error.WriteLine($"Fel: {ex.Message}");
            context = ObdQualificationContext.None;
            return false;
        }
    }

    private static void Usage()
    {
        Console.Error.WriteLine("Användning:");
        Console.Error.WriteLine("  AudiAI.Bridge32 --selftest");
        Console.Error.WriteLine("  AudiAI.Bridge32 --probe <j2534-dll> [--no-open]");
        Console.Error.WriteLine("  AudiAI.Bridge32 --bridge --simulate");
    }
}
