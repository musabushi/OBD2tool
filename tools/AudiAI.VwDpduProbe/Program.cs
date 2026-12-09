using AudiAI.VwDpduProbe;

if (!ProbeOptions.TryParse(args, out var options, out var error))
{
    Console.Error.WriteLine(error);
    Console.Error.WriteLine("Användning: AudiAI.VwDpduProbe [--modules] [--dll <sökväg>] [--help]");
    return 1;
}

if (options.ShowHelp)
{
    Console.WriteLine("AudiAI.VwDpduProbe — läs-only D-PDU-probe för VW PDUAPI");
    Console.WriteLine("  (inget)       PDUConstruct → PDUDestruct");
    Console.WriteLine("  --modules     även PDUGetModuleIds (endast uppräkning, ingen biltrafik)");
    Console.WriteLine("  --dll <path>  annan PDUAPI-dll");
    return 0;
}

Console.WriteLine($"DLL: {options.DllPath}");
return 0;
