using System;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.ObdII;
using AudiAI.Core.ObdII;

namespace OBDIITest;

class Program
{
    static async Task Main(string[] args)
    {
        // Sökväg till den publicerade 32-bitarsvärden
        var hostExe = @"artifacts\j2534host\AudiAI.J2534Host.exe";

        Console.WriteLine("=== OBD-II Test mot riktig bil ===");
        Console.WriteLine($"Värd: {hostExe}");
        Console.WriteLine();

        // Kontrollera att värden finns
        if (!System.IO.File.Exists(hostExe))
        {
            Console.WriteLine($"FEL: Värden hittades inte: {hostExe}");
            Console.WriteLine("Kör först: dotnet publish src/AudiAI.J2534Host -c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts/j2534host");
            return;
        }

        BridgeClient? bridge = null;
        try
        {
            // 1. Starta 32-bitarsvärden
            Console.WriteLine("Startar 32-bitars J2534-värd...");
            bridge = BridgeClient.StartProcess(hostExe, ["--j2534"], TimeSpan.FromSeconds(30));
            Console.WriteLine("Värden startad.");

            // 2. Öppna enhet
            Console.WriteLine("Öppnar J2534-enhet...");
            var deviceId = await bridge.OpenAsync(null);
            Console.WriteLine($"Enhet öppnad: deviceId={deviceId}");

            // 3. Anslut kanal (CAN, 500000 baud - vanlig hastighet för A3 8P)
            Console.WriteLine("Ansluter kanal (CAN, 500000 baud)...");
            var channelId = await bridge.ConnectAsync(deviceId, "CAN", 500_000);
            Console.WriteLine($"Kanal ansluten: channelId={channelId}");

            // 4. Skapa OBD-II klient
            var obdClient = new ObdIIClient(bridge, channelId);
            await obdClient.OpenAsync();
            Console.WriteLine("OBD-II klient öppnad.");
            Console.WriteLine();

            // 5. Testa Mode 01 PID 0x00 (stödda PIDs)
            Console.WriteLine(">>> Test: Mode 01 PID 0x00 (Stödda PIDs)");
            var result1 = await obdClient.SendRequestAsync(
                new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00),
                TimeSpan.FromSeconds(5));
            if (result1.Success && result1.Response is not null)
            {
                Console.WriteLine($"Svar: Mode=0x{result1.Response.Mode:X2}, PID=0x{result1.Response.Pid:X2}, Data={Convert.ToHexString(result1.Response.Data.ToArray())}");
            }
            else
            {
                Console.WriteLine($"Misslyckades: {result1.Message}");
            }
            Console.WriteLine();

            // 6. Testa Mode 01 PID 0x0C (Motorvarvtal)
            Console.WriteLine(">>> Test: Mode 01 PID 0x0C (Motorvarvtal)");
            var result2 = await obdClient.SendRequestAsync(
                new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C),
                TimeSpan.FromSeconds(5));
            if (result2.Success && result2.Response is not null)
            {
                Console.WriteLine($"Svar: Mode=0x{result2.Response.Mode:X2}, PID=0x{result2.Response.Pid:X2}, Data={Convert.ToHexString(result2.Response.Data.ToArray())}");
                if (result2.Response.Data.Count >= 2)
                {
                    var raw = (ushort)((result2.Response.Data[0] << 8) | result2.Response.Data[1]);
                    var rpm = raw * 0.25;
                    Console.WriteLine($"Beräknat varvtal: {rpm:F1} rpm");
                }
            }
            else
            {
                Console.WriteLine($"Misslyckades: {result2.Message}");
            }
            Console.WriteLine();

            // 7. Testa Mode 03 (Bekräftade felkoder)
            Console.WriteLine(">>> Test: Mode 03 (Bekräftade felkoder)");
            var result3 = await obdClient.SendRequestAsync(
                new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00),
                TimeSpan.FromSeconds(5));
            if (result3.Success && result3.Response is not null)
            {
                Console.WriteLine($"Svar: Mode=0x{result3.Response.Mode:X2}, PID=0x{result3.Response.Pid:X2}, Data={Convert.ToHexString(result3.Response.Data.ToArray())}");
            }
            else
            {
                Console.WriteLine($"Misslyckades: {result3.Message}");
            }
            Console.WriteLine();

            // 8. Testa Mode 09 PID 0x02 (VIN)
            Console.WriteLine(">>> Test: Mode 09 PID 0x02 (VIN)");
            var result4 = await obdClient.SendRequestAsync(
                new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02),
                TimeSpan.FromSeconds(5));
            if (result4.Success && result4.Response is not null)
            {
                Console.WriteLine($"Svar: Mode=0x{result4.Response.Mode:X2}, PID=0x{result4.Response.Pid:X2}, Data={Convert.ToHexString(result4.Response.Data.ToArray())}");
                var vinBytes = result4.Response.Data.ToArray();
                if (vinBytes.Length >= 2 && vinBytes[0] == 0x49 && vinBytes[1] == 0x02)
                {
                    var vin = System.Text.Encoding.ASCII.GetString(vinBytes, 2, vinBytes.Length - 2).TrimEnd('\0');
                    Console.WriteLine($"VIN: {vin}");
                }
            }
            else
            {
                Console.WriteLine($"Misslyckades: {result4.Message}");
            }

            Console.WriteLine();
            Console.WriteLine("Test klart. Tryck på valfri tangent för att avsluta...");
            Console.ReadKey();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FEL: {ex}");
            if (ex.InnerException is not null)
            {
                Console.WriteLine($"Inner: {ex.InnerException}");
            }
        }
        finally
        {
            if (bridge is not null)
            {
                await bridge.DisposeAsync();
            }
        }
    }
}
