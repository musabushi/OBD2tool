namespace AudiAI.Core.Abstractions;

/// <summary>
/// The VAS 6154 interface. Integration may only use documented, vendor-provided APIs.
/// No part of ODIS is inspected, modified or automated.
/// </summary>
public interface IVAS6154Interface : IVehicleInterface
{
    /// <summary>True when a matching USB/PnP device was seen during discovery.</summary>
    bool DevicePresent { get; }
}
