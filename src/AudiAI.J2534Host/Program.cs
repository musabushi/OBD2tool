using System.Runtime.InteropServices;
using AudiAI.Communication.Bridge;
using AudiAI.Core.Bridge;

namespace AudiAI.J2534Host;

/// <summary>
/// 32-bit console host for the J2534 diagnostic bridge. Given <c>--j2534</c> it loads the
/// vendor J2534 DLL via P/Invoke, wraps <see cref="J2534PassThruApi"/> in a <see cref="BridgeServer"/>
/// and runs the read-only bridge line protocol (<c>ping/open/close/connect/disconnect</c>)
/// over stdin/stdout.
/// </summary>
internal static class Program
{
    private const int NativeBackendNotImplemented = 3;

    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args.Contains("--selftest", StringComparer.OrdinalIgnoreCase))
        {
            return SelfTest();
        }

        switch (args[0].ToLowerInvariant())
        {
            case "--j2534":
                return await RunJ2534BridgeAsync().ConfigureAwait(false);

            case "--probe" when args.Length >= 2:
                var allowOpen = !args.Contains("--no-open", StringComparer.OrdinalIgnoreCase);
                return J2534NativeProbe.Run(args[1], allowOpen);

            case "--bridge":
                var simulate = args.Contains("--simulate", StringComparer.OrdinalIgnoreCase);
                if (!simulate)
                {
                    Console.Error.WriteLine("Den inbyggda J2534-backenden är inte implementerad ännu (fas 3, steg 3).");
                    Console.Error.WriteLine("Kör med --bridge --simulate för att använda simulatorn.");
                    return NativeBackendNotImplemented;
                }

                var simulated = new BridgeServer(
                    new SimulatedPassThru(),
                    Console.In,
                    Console.Out,
                    message => Console.Error.WriteLine(message));
                await simulated.RunAsync().ConfigureAwait(false);
                return 0;

            default:
                Usage();
                return 2;
        }
    }

    private static int SelfTest()
    {
        var is32Bit = RuntimeInformation.ProcessArchitecture == Architecture.X86;

        Console.WriteLine("AudiAI.J2534Host selftest");
        Console.WriteLine($"  ProcessArchitecture : {RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine($"  Is32BitProcess      : {is32Bit}");
        Console.WriteLine($"  Framework           : {RuntimeInformation.FrameworkDescription}");
        Console.WriteLine("  J2534-anrop         : inga (använd --j2534)");

        return is32Bit ? 0 : 1;
    }

    private static async Task<int> RunJ2534BridgeAsync()
    {
        IPassThruApi api;
        try
        {
            api = new J2534PassThruApi();
        }
        catch (BridgeException ex)
        {
            Console.Error.WriteLine($"Kunde inte starta J2534-bryggan: {ex.Message}");
            return NativeBackendNotImplemented;
        }

        var server = new BridgeServer(
            api,
            Console.In,
            Console.Out,
            message => Console.Error.WriteLine(message));

        await server.RunAsync().ConfigureAwait(false);
        return 0;
    }

    private static void Usage()
    {
        Console.Error.WriteLine("Användning:");
        Console.Error.WriteLine("  AudiAI.J2534Host --selftest");
        Console.Error.WriteLine("  AudiAI.J2534Host --j2534");
        Console.Error.WriteLine("  AudiAI.J2534Host --probe <j2534-dll> [--no-open]");
        Console.Error.WriteLine("  AudiAI.J2534Host --bridge --simulate");
    }
}
