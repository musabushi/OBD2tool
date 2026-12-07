using AudiAI.Core.Models;

namespace AudiAI.Communication.J2534;

/// <summary>Reads the architecture of a native library without loading it.</summary>
public interface IPeBitnessProbe
{
    TransportBitness Read(string path);
}

/// <summary>Tiny filesystem abstraction so discovery logic is testable.</summary>
public interface IFileProbe
{
    bool Exists(string path);
}
