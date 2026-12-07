using System.Reflection.PortableExecutable;
using AudiAI.Core.Models;

namespace AudiAI.Communication.J2534;

/// <summary>
/// Determines the machine type from the PE header. This is deliberately a header read, not a
/// <c>LoadLibrary</c>: loading a 32-bit DLL into a 64-bit process is exactly what must be avoided.
/// </summary>
public sealed class PeBitnessProbe : IPeBitnessProbe
{
    public TransportBitness Read(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return TransportBitness.Unknown;
        }

        try
        {
            using var stream = File.OpenRead(path);
            using var reader = new PEReader(stream);

            // A managed image can be AnyCPU (I386 machine + ILONLY), so its COFF machine type
            // says nothing about which process may load it. J2534 vendor drivers are native;
            // anything managed is therefore not classifiable here and must not be guessed.
            if (reader.PEHeaders.CorHeader is not null)
            {
                return TransportBitness.Unknown;
            }

            return reader.PEHeaders.CoffHeader.Machine switch
            {
                Machine.I386 => TransportBitness.X86,
                Machine.Amd64 => TransportBitness.X64,
                Machine.Arm64 => TransportBitness.Arm64,
                _ => TransportBitness.Unknown
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or BadImageFormatException)
        {
            return TransportBitness.Unknown;
        }
    }
}
