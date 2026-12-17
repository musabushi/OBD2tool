using System.Runtime.InteropServices;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.J2534;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Bridge;
using AudiAI.Core.ObdII;

namespace AudiAI.J2534Host;

/// <summary>
/// 32-bit console host for the J2534 diagnostic bridge. Given <c>--j2534</c> it loads the
/// vendor J2534 DLL via P/Invoke, wraps it in a <see cref="BridgeServer"/>
/// and runs the read-only bridge line protocol (<c>ping/open/close/connect/disconnect</c>)
/// over stdin/stdout.
/// </summary>
internal static class Program
{
    private const int NativeBackendNotImplemented = 3;

    // Default path to MongoosePro JLR J2534 DLL
    private const string DefaultMongooseDll = @"C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll";

    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args.Contains("--selftest", StringComparer.OrdinalIgnoreCase))
        {
            return SelfTest();
        }

        switch (args[0].ToLowerInvariant())
        {
            case "--j2534":
                return await RunJ2534BridgeAsync(args).ConfigureAwait(false);

            case "--probe" when args.Length >= 2:
                var allowOpen = !args.Contains("--no-open", StringComparer.OrdinalIgnoreCase);
                return J2534NativeProbe.Run(args[1], allowOpen);

            case "--vbatt":
                return await ReadBatteryVoltageAsync(args).ConfigureAwait(false);

            case "--bridge":
                var simulate = args.Contains("--simulate", StringComparer.OrdinalIgnoreCase);
                if (!simulate)
                {
                    Console.Error.WriteLine("Den inbyggda J2534-backenden är inte implementerad ännu (fas 3, steg 3).");
                    Console.Error.WriteLine("Kör med --bridge --simulate för att använda simulatorn.");
                    return NativeBackendNotImplemented;
                }

                if (!TryParseQualificationContext(args, out var simQualContext))
                {
                    return 2;
                }

                var simulated = new BridgeServer(
                    new SimulatedPassThru(),
                    Console.In,
                    Console.Out,
                    message => Console.Error.WriteLine(message),
                    simQualContext);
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

    private static async Task<int> RunJ2534BridgeAsync(string[] args)
    {
        var dllPath = ParseDllPath(args);
        if (!TryParseQualificationContext(args, out var qualificationContext))
        {
            return 2;
        }

        IPassThruApi api;
        try
        {
            api = new J2534NativeApi(dllPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Kunde inte starta J2534-bryggan: {ex.Message}");
            return NativeBackendNotImplemented;
        }

        var server = new BridgeServer(
            api,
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
                    $"J2534Host kan inte köra kvalificeringsscenarier för transporten {policy.Mode}. " +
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

    private static string ParseDllPath(string[] args)
    {
        var dllPath = DefaultMongooseDll;
        for (var i = 1; i < args.Length; i++)
        {
            if (args[i] == "--dll" && i + 1 < args.Length)
            {
                dllPath = args[i + 1];
                i++;
            }
        }

        return dllPath;
    }

    /// <summary>
    /// Read-only diagnostic: reports the voltage the adapter measures on the OBD connector.
    /// It opens and closes a channel but never sends an OBD request.
    /// </summary>
    private static async Task<int> ReadBatteryVoltageAsync(string[] args)
    {
        var dllPath = ParseDllPath(args);
        using var api = new J2534NativeApi(dllPath);

        int deviceId = -1;
        int channelId = -1;
        try
        {
            deviceId = api.Open(null);
            channelId = api.Connect(deviceId, "ISO15765", 500_000);
            var millivolts = api.ReadBatteryMillivolts(deviceId);
            Console.WriteLine($"Spänning på OBD-kontakten: {millivolts / 1000.0:0.00} V ({millivolts} mV)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Kunde inte läsa spänningen: {ex.Message}");
            return NativeBackendNotImplemented;
        }
        finally
        {
            if (channelId >= 0)
            {
                try { api.Disconnect(deviceId, channelId); } catch { }
            }

            if (deviceId >= 0)
            {
                try { api.Close(deviceId); } catch { }
            }
        }
    }

    private static void Usage()
    {
        Console.Error.WriteLine("Användning:");
        Console.Error.WriteLine("  AudiAI.J2534Host --selftest");
        Console.Error.WriteLine("  AudiAI.J2534Host --j2534 [--dll <path-to-j2534-dll>]");
        Console.Error.WriteLine("  AudiAI.J2534Host --vbatt [--dll <path-to-j2534-dll>]");
        Console.Error.WriteLine("  AudiAI.J2534Host --probe <j2534-dll> [--no-open]");
        Console.Error.WriteLine("  AudiAI.J2534Host --bridge --simulate");
    }
}
