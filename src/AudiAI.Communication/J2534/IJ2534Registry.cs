namespace AudiAI.Communication.J2534;

/// <summary>Abstraction over the PassThruSupport registry so discovery can be tested without a machine.</summary>
public interface IJ2534Registry
{
    IReadOnlyList<RawJ2534Registration> ReadRegistrations();
}
