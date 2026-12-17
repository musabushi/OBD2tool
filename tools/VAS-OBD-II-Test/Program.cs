using System.Net.Sockets;
using System.Text;
using AudiAI.Core.ObdII;

namespace VasObdIITest;

class Program
{
    private const string Host = "192.168.13.69";
    private const int Port = 13400;

    static async Task Main(string[] args)
    {
        if (args is ["--dpdu-read", .. var options])
        {
            Environment.ExitCode = await DpduObdValidation.RunAsync(options);
            return;
        }
        if (args is ["--help"])
        {
            Console.WriteLine(DpduObdValidation.Usage);
            return;
        }
        if (args.Length != 0)
        {
            Console.Error.WriteLine(DpduObdValidation.Usage);
            Environment.ExitCode = 2;
            return;
        }

        Console.WriteLine("=== VAS 6154A OBD-II Test (TCP/DoIP) ===");
        Console.WriteLine($"Ansluter till {Host}:{Port}...");
        Console.WriteLine();

        using var client = new TcpClient();
        try
        {
            await client.ConnectAsync(Host, Port, CancellationToken.None);
            Console.WriteLine("TCP-anslutning upprättad.");
            Console.WriteLine();

            using var stream = client.GetStream();
            using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
            using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);

            // Test 1: Mode 01 PID 0x00 (Stödda PIDs)
            await TestPid(stream, writer, reader, ObdIIMode.ShowCurrentData, 0x00, "Stödda PIDs (01-20)");

            // Test 2: Mode 01 PID 0x0C (Motorvarvtal)
            await TestPid(stream, writer, reader, ObdIIMode.ShowCurrentData, 0x0C, "Motorvarvtal");

            // Test 3: Mode 03 (Bekräftade felkoder)
            await TestPid(stream, writer, reader, ObdIIMode.ShowConfirmedDTCs, 0x00, "Bekräftade felkoder");

            // Test 4: Mode 09 PID 0x02 (VIN)
            await TestPid(stream, writer, reader, ObdIIMode.RequestVehicleInformation, 0x02, "VIN");

            Console.WriteLine();
            Console.WriteLine("Test klart. Tryck på valfri tangent för att avsluta...");
            Console.ReadKey();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FEL: {ex.Message}");
            if (ex.InnerException is not null)
            {
                Console.WriteLine($"Inner: {ex.InnerException.Message}");
            }
            Console.WriteLine();
            Console.WriteLine("Tryck på valfri tangent för att avsluta...");
            Console.ReadKey();
        }
    }

    static async Task TestPid(Stream stream, BinaryWriter writer, BinaryReader reader, byte mode, byte pid, string label)
    {
        Console.WriteLine($">>> Test: Mode 0x{mode:X2} PID 0x{pid:X2} ({label})");

        // Bygg OBD-II request frame: [mode, pid]
        var requestBytes = ObdIIProtocol.Encode(new ObdIIRequest(mode, pid));
        var hexData = Convert.ToHexString(requestBytes);

        Console.WriteLine($"Skickar: {hexData}");

        try
        {
            // Skicka som hex-text följt av newline (vanligt för DoIP/TCP diagnostik)
            var sendBytes = Encoding.ASCII.GetBytes(hexData + "\n");
            await stream.WriteAsync(sendBytes, 0, sendBytes.Length);
            await stream.FlushAsync();

            // Läs svar (timeout efter 5 sekunder)
            var responseBytes = new byte[4096];
            var bytesRead = await stream.ReadAsync(responseBytes, 0, responseBytes.Length, CancellationToken.None);

            if (bytesRead == 0)
            {
                Console.WriteLine("Inget svar mottaget.");
                Console.WriteLine();
                return;
            }

            var responseHex = Convert.ToHexString(responseBytes[..bytesRead]);
            Console.WriteLine($"Mottaget ({bytesRead} bytes): {responseHex}");

            // Försök avkoda som OBD-II response
            try
            {
                var response = ObdIIProtocol.Decode(responseBytes[..bytesRead]);
                Console.WriteLine($"  Mode: 0x{response.Mode:X2}, PID: 0x{response.Pid:X2}");
                Console.WriteLine($"  Data: {Convert.ToHexString(response.Data.ToArray())}");

                // Tolka vanliga svar
                if (response.Mode == (byte)(mode | 0x40) && response.Data.Count > 0)
                {
                    switch (mode)
                    {
                        case ObdIIMode.ShowCurrentData when pid == 0x0C:
                            if (response.Data.Count >= 2)
                            {
                                var raw = (ushort)((response.Data[0] << 8) | response.Data[1]);
                                var rpm = raw * 0.25;
                                Console.WriteLine($"  => Motorvarvtal: {rpm:F1} rpm");
                            }
                            break;

                        case ObdIIMode.RequestVehicleInformation when pid == 0x02:
                            if (response.Data.Count >= 2 && response.Data[0] == 0x49 && response.Data[1] == 0x02)
                            {
                                var vin = Encoding.ASCII.GetString(response.Data.ToArray(), 2, response.Data.Count - 2).TrimEnd('\0');
                                Console.WriteLine($"  => VIN: {vin}");
                            }
                            break;

                        case ObdIIMode.ShowConfirmedDTCs:
                            var dtcs = new List<string>();
                            var data = response.Data.ToArray();
                            for (var i = 0; i + 2 < data.Length; i += 3)
                            {
                                dtcs.Add(ObdIIProtocol.DecodeDtc(data[i], data[i + 1]));
                            }
                            Console.WriteLine($"  => Felkoder: {string.Join(", ", dtcs)}");
                            break;
                    }
                }
            }
            catch (Exception decodeEx)
            {
                Console.WriteLine($"  (Kunde inte avkoda som OBD-II: {decodeEx.Message})");
            }

            Console.WriteLine();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Fel vid kommunikation: {ex.Message}");
            Console.WriteLine();
        }

        await Task.Delay(500); // Liten paus mellan förfrågningar
    }
}
