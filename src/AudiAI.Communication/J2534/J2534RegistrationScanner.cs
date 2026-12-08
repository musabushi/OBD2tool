using AudiAI.Core.Models;

namespace AudiAI.Communication.J2534;

/// <summary>
/// Classifies installed J2534 providers. It never loads a driver and never opens a device;
/// it only answers "is this driver present and could it be loaded by this process?".
/// </summary>
public sealed class J2534RegistrationScanner
{
    private readonly IJ2534Registry _registry;
    private readonly IFileProbe _files;
    private readonly IPeBitnessProbe _bitness;
    private readonly bool _processIs64Bit;

    public J2534RegistrationScanner(
        IJ2534Registry registry,
        IFileProbe files,
        IPeBitnessProbe bitness,
        bool? processIs64Bit = null)
    {
        _registry = registry;
        _files = files;
        _bitness = bitness;
        _processIs64Bit = processIs64Bit ?? Environment.Is64BitProcess;
    }

    public IReadOnlyList<DiagnosticInterfaceDescriptor> Scan()
    {
        var descriptors = new List<DiagnosticInterfaceDescriptor>();

        foreach (var registration in _registry.ReadRegistrations())
        {
            descriptors.Add(Describe(registration));
        }

        return descriptors
            .OrderBy(d => d.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private DiagnosticInterfaceDescriptor Describe(RawJ2534Registration registration)
    {
        var common = new DiagnosticInterfaceDescriptor
        {
            Id = $"j2534:{registration.Name}",
            DisplayName = registration.Name,
            Technology = "J2534",
            Vendor = registration.Vendor,
            LibraryPath = registration.FunctionLibrary
        };

        if (!_files.Exists(registration.FunctionLibrary))
        {
            return common with
            {
                Bitness = TransportBitness.Unknown,
                Availability = InterfaceAvailability.DriverMissing,
                StatusReason = "Registrerad drivrutin saknas på disk."
            };
        }

        var bitness = _bitness.Read(registration.FunctionLibrary);

        if (bitness == TransportBitness.Unknown)
        {
            return common with
            {
                Bitness = TransportBitness.Unknown,
                Availability = InterfaceAvailability.IncompatibleBitness,
                StatusReason = "Kunde inte verifiera drivrutinens arkitektur."
            };
        }

        var incompatible = _processIs64Bit ? bitness == TransportBitness.X86 : bitness == TransportBitness.X64;
        if (incompatible)
        {
            var remedy = _processIs64Bit
                ? "Kan öppnas via 32-bitarshosten (AudiAI.J2534Host)."
                : "Kräver en 64-bitarsprocess.";

            return common with
            {
                Bitness = bitness,
                Availability = InterfaceAvailability.IncompatibleBitness,
                StatusReason = $"Drivrutinen är {Describe(bitness)} och kan inte läsas i denna process. {remedy}"
            };
        }

        return common with
        {
            Bitness = bitness,
            Availability = InterfaceAvailability.DriverReady,
            StatusReason = "Drivrutin verifierad. Fysisk adapter och kommunikation är inte testad (fas 3)."
        };
    }

    private static string Describe(TransportBitness bitness) => bitness switch
    {
        TransportBitness.X86 => "x86 (32-bit)",
        TransportBitness.X64 => "x64 (64-bit)",
        TransportBitness.Arm64 => "ARM64",
        _ => "okänd"
    };
}
