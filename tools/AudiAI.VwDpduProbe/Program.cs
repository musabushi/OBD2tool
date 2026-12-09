using System.IO;
using System.Runtime.InteropServices;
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

var nativeDllPath = options.DllPath;
if (!File.Exists(nativeDllPath))
{
    Console.Error.WriteLine($"DLL hittades inte: {nativeDllPath}");
    return 4;
}

using var api = PduNative.Load(nativeDllPath, out var loadError);
if (api is null)
{
    Console.Error.WriteLine(loadError ?? "DLL kunde inte laddas.");
    return 4;
}

// Fas 1: PDUConstruct → PDUDestruct
var constructStatus = api.Construct(out var apiTag);
Console.WriteLine($"PDUConstruct: 0x{constructStatus:X8} ({constructStatus})");

if (constructStatus != 0)
{
    Console.WriteLine("PDUDestruct anropas inte eftersom konstruktionen misslyckades.");
    Console.WriteLine("Ingen anslutning till bil har gjorts. Inga ComLogicalLinks skapades.");
    return 2;
}

if (!options.IncludeModules)
{
    var destructStatus = api.Destruct(apiTag);
    Console.WriteLine($"PDUDestruct:   0x{destructStatus:X8} ({destructStatus})");
    Console.WriteLine("Ingen anslutning till bil har gjorts. Inga ComLogicalLinks skapades.");
    return 0;
}

// Fas 2: PDUGetModuleIds — enbart uppräkning, ingen biltrafik.
var moduleIdsStatus = api.GetModuleIds(apiTag, out var moduleItemPtr);
Console.WriteLine($"PDUGetModuleIds: 0x{moduleIdsStatus:X8} ({moduleIdsStatus})");

if (moduleIdsStatus != 0)
{
    api.DestroyItem(moduleItemPtr);
    api.Destruct(apiTag);
    Console.WriteLine("Ingen anslutning till bil har gjorts. Inga ComLogicalLinks skapades.");
    return 2;
}

// Validera strukturen innan någon pekare läses.
var item = Marshal.PtrToStructure<PduNative.PduModuleItem>(moduleItemPtr);
if (item.ItemType != PduNative.ModuleItemType || item.NumEntries > PduNative.MaxModuleEntries)
{
    Console.WriteLine(
        $"Strukturkontroll misslyckades (ItemType=0x{item.ItemType:X4}, NumEntries={item.NumEntries}). Ingen pekare lästes.");
    api.DestroyItem(moduleItemPtr);
    api.Destruct(apiTag);
    Console.WriteLine("Ingen anslutning till bil har gjorts. Inga ComLogicalLinks skapades.");
    return 3;
}

var moduleSize = Marshal.SizeOf<PduNative.PduModuleData>();
Console.WriteLine($"Moduler: {item.NumEntries}");
for (var i = 0u; i < item.NumEntries; i++)
{
    var dataPtr = new IntPtr(moduleItemPtr.ToInt64() + IntPtr.Size + i * moduleSize);
    var data = Marshal.PtrToStructure<PduNative.PduModuleData>(dataPtr);
    var name = data.VendorModuleName != IntPtr.Zero
        ? Marshal.PtrToStringAnsi(data.VendorModuleName) ?? "(namnlös)"
        : "(namnlös)";
    Console.WriteLine(
        $"  [{i}] modultyp=0x{data.ModuleTypeId:X4} hMod=0x{data.HMod:X4} namn={name} status=0x{data.ModuleStatus:X8}");
}

api.DestroyItem(moduleItemPtr);
api.Destruct(apiTag);
Console.WriteLine("Ingen anslutning till bil har gjorts. Inga ComLogicalLinks skapades.");
return 0;
