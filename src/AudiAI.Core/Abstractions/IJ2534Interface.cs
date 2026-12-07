namespace AudiAI.Core.Abstractions;

/// <summary>
/// A registered SAE J2534 PassThru interface. Phase 1 only discovers and describes these;
/// PassThruOpen/Connect are implemented in a later phase behind the 32-bit bridge.
/// </summary>
public interface IJ2534Interface : IVehicleInterface
{
    /// <summary>Absolute path to the vendor's PassThru DLL.</summary>
    string LibraryPath { get; }

    /// <summary>True when the registration came from the 32-bit registry view.</summary>
    bool RegisteredIn32BitView { get; }
}
