using AudiAI.Core.Models;

namespace AudiAI.Core.Abstractions;

/// <summary>Result of probing an interface for availability. Probing never writes to a vehicle.</summary>
public sealed record InterfaceProbeResult(InterfaceAvailability Availability, string Message)
{
    public bool IsUsable => Availability is InterfaceAvailability.DriverReady
        or InterfaceAvailability.DevicePresent
        or InterfaceAvailability.Connected;
}

/// <summary>
/// Base contract for every diagnostic transport. Implementations must be read-only until a
/// later phase explicitly adds verified write support.
/// </summary>
public interface IVehicleInterface
{
    DiagnosticInterfaceDescriptor Descriptor { get; }

    Task<InterfaceProbeResult> ProbeAsync(CancellationToken cancellationToken = default);
}
