namespace AudiAI.Core.Models;

/// <summary>
/// Honest state of a diagnostic interface. Nothing reaches <see cref="Connected"/> until a
/// verified communication has taken place, which is out of scope for the discovery phase.
/// </summary>
public enum InterfaceAvailability
{
    /// <summary>No registration or device was found at all.</summary>
    NotInstalled = 0,

    /// <summary>A registration exists but the driver file is missing or unreadable.</summary>
    DriverMissing = 1,

    /// <summary>The driver exists but cannot be loaded into the current process bitness.</summary>
    IncompatibleBitness = 2,

    /// <summary>The driver is present and loadable. The physical adapter is NOT verified.</summary>
    DriverReady = 3,

    /// <summary>A USB/PnP device is visible. Communication is NOT verified.</summary>
    DevicePresent = 4,

    /// <summary>No device is attached.</summary>
    NotConnected = 5,

    /// <summary>Reserved for a verified live connection. Never set in the discovery phase.</summary>
    Connected = 6
}
