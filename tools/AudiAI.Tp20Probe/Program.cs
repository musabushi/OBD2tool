using AudiAI.Communication.Pdu;

if (args is not [_] && args is not [_, "--read-ecu-01"])
{
    Console.WriteLine("AudiAI.Tp20Probe <ODIS-protokollvariant> [--read-ecu-01]");
    return 2;
}

try
{
    if (!VwTp20Identification.SupportsInstalledProfile(1, args[0]))
    {
        Console.Error.WriteLine("Ingen matchande VW-profil för motorstyrdon 01.");
        return 1;
    }

    Console.WriteLine("Offline · VAS 6154A · KWP2000/TP20 · VW 34.0.0 · MDF matchar.");
    if (args.Length == 1) return 0;

    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        stop.Cancel();
    };
    var result = await VwTp20Identification.ReadAsync(1, args[0], stop.Token);
    Console.WriteLine($"ECU {result.LogicalAddress:X2} · identifieringssvar med {result.Record.Length} databyte.");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
