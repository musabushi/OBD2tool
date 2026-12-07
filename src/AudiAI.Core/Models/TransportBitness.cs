namespace AudiAI.Core.Models;

/// <summary>
/// Bitness of a native transport library or of the process that would load it.
/// J2534 drivers are frequently 32-bit only, so this must be known before loading anything.
/// </summary>
public enum TransportBitness
{
    Unknown = 0,
    X86 = 1,
    X64 = 2,
    Arm64 = 3
}
