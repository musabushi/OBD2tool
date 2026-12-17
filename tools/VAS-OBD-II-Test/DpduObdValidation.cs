using System.Diagnostics;
using System.Globalization;
using System.Text;
using AudiAI.Communication.Pdu;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace VasObdIITest;

internal static class DpduObdValidation
{
    internal const string Usage =
        "VAS-OBD-II-Test --dpdu-read <absolut DLL-sökväg> <TX hex> <RX hex> [--checks] (x64)";

    internal static async Task<int> RunAsync(string[] args)
    {
        if (args is not [_, _, _] and not [_, _, _, "--checks"] ||
            !Path.IsPathFullyQualified(args[0]) || !File.Exists(args[0]) ||
            !TryCanId(args[1], out var requestId) || !TryCanId(args[2], out var responseId) ||
            requestId == 0x7DF || requestId == responseId || !Environment.Is64BitProcess)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, args) =>
        {
            args.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += handler;
        try
        {
            if (!PduApiLoader.TryLoad(args[0], out var api, out var error))
            {
                Console.Error.WriteLine(error);
                return 1;
            }

            var elapsed = Stopwatch.StartNew();
            await using var session = new Vas6154PduSession(api!, line => Console.WriteLine($"{elapsed.ElapsedMilliseconds,6} ms {line}"),
                (requestId, responseId), PduIsoTpServices.Obd);
            var opened = await session.OpenAsync(cancellation.Token);
            Console.WriteLine(opened.Message);
            if (!opened.Success)
            {
                return 1;
            }

            var success = false;
            var closed = false;
            try
            {
                var pids = await ReadAsync(session, new ObdIIRequest(0x01, 0x00), cancellation.Token);
                success = pids.Success && (args.Length == 3 ||
                    await RunChecksAsync(session, pids.Response!, cancellation.Token));
            }
            finally
            {
                var close = await session.CloseAsync();
                closed = close.Success;
                Console.WriteLine(closed ? "D-PDU-session stängd." : close.Message);
            }
            return success && closed ? 0 : 1;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Provet avbröts.");
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= handler;
        }
    }

    private static bool TryCanId(string value, out uint id) =>
        uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out id) &&
        id is > 0 and <= 0x7FF;

    private static async Task<bool> RunChecksAsync(Vas6154PduSession session, ObdIIResponse pids, CancellationToken token)
    {
        if (Supports(pids, 0x0C))
        {
            var rpm = await ReadAsync(session, new ObdIIRequest(0x01, 0x0C), token);
            if (!rpm.Success)
            {
                return false;
            }
            Console.WriteLine($"Motorvarvtal: {(rpm.Response!.Data[0] * 256 + rpm.Response.Data[1]) / 4.0:F2} rpm.");
        }
        else
        {
            Console.WriteLine("PID 0C saknas i stödbitmap.");
        }

        var information = await ReadAsync(session, new ObdIIRequest(0x09, 0x00), token);
        if (!information.Success && information.Failure != DiagnosticReadFailure.Unsupported)
        {
            return false;
        }
        if (information.Response is { } info)
        {
            if (info.Data.Count != 4)
            {
                Console.Error.WriteLine("Ogiltig längd i Mode 09-stödbitmap.");
                return false;
            }
            if (Supports(info, 0x02))
            {
                var vin = await ReadAsync(session, new ObdIIRequest(0x09, 0x02), token);
                if (!vin.Success || vin.Response!.Data is not [1, ..] || vin.Response.Data.Count != 18 ||
                    !VehicleIdentificationNumber.IsValid(Encoding.ASCII.GetString([.. vin.Response.Data.Skip(1)])))
                {
                    Console.Error.WriteLine("VIN kunde inte valideras.");
                    return false;
                }
                Console.WriteLine("VIN-format validerat. VIN visas inte.");
            }
            else
            {
                Console.WriteLine("VIN-PID saknas i Mode 09-stödbitmap.");
            }
        }

        foreach (var mode in new[] { ObdIIMode.ShowConfirmedDTCs, ObdIIMode.ShowPendingDTCs })
        {
            var dtcs = await ReadAsync(session, new ObdIIRequest(mode), token);
            if (!dtcs.Success && dtcs.Failure != DiagnosticReadFailure.Unsupported)
            {
                return false;
            }
            if (dtcs.Response is { DtcCount: { } count })
            {
                Console.WriteLine($"Validerat DTC-antal: {count}.");
            }
        }

        for (var index = 0; index < 2; index++)
        {
            var repeated = await ReadAsync(session, new ObdIIRequest(0x01, 0x00), token);
            if (!repeated.Success || !pids.Data.SequenceEqual(repeated.Response!.Data))
            {
                Console.Error.WriteLine("Stödbitmap kunde inte upprepas.");
                return false;
            }
        }
        return true;
    }

    private static bool Supports(ObdIIResponse bitmap, int pid) =>
        (bitmap.Data[(pid - 1) / 8] & (0x80 >> ((pid - 1) % 8))) != 0;

    private static async Task<ObdIIResult> ReadAsync(
        Vas6154PduSession session, ObdIIRequest request, CancellationToken token)
    {
        var timer = Stopwatch.StartNew();
        var result = await session.SendObdRequestAsync(request, cancellationToken: token);
        Console.WriteLine(result.Response is { } response
            ? $"{Convert.ToHexString(request.ToBytes())}: tjänst 0x{response.Mode:X2}, {response.Data.Count} databyte, {timer.ElapsedMilliseconds} ms."
            : $"{Convert.ToHexString(request.ToBytes())}: {result.Failure}, {timer.ElapsedMilliseconds} ms. {result.Message}");
        return result;
    }
}
