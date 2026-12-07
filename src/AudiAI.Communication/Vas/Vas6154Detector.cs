using AudiAI.Core.Models;

namespace AudiAI.Communication.Vas;

/// <summary>
/// Detects whether a VAS 6154 (or a closely related VAS interface) is visible as a PnP device.
/// A visible device is reported as <see cref="InterfaceAvailability.DevicePresent"/> only -
/// communication is never claimed, because no documented API call has been made.
/// </summary>
public sealed class Vas6154Detector
{
    private static readonly string[] NameMarkers =
    [
        "VAS 6154",
        "VAS6154",
        "VAS 5054",
        "VAS5054",
        "SPX-MVCI",
        "SPX MVCI"
    ];

    private readonly IPnpDeviceEnumerator _enumerator;

    public Vas6154Detector(IPnpDeviceEnumerator enumerator) => _enumerator = enumerator;

    public DiagnosticInterfaceDescriptor Detect()
    {
        PnpDevice? match = null;

        foreach (var device in _enumerator.GetDevices())
        {
            if (NameMarkers.Any(marker => device.Name.Contains(marker, StringComparison.OrdinalIgnoreCase)))
            {
                match = device;
                break;
            }
        }

        if (match is null)
        {
            return new DiagnosticInterfaceDescriptor
            {
                Id = "vas6154",
                DisplayName = "VAS 6154",
                Technology = "VAS 6154",
                Vendor = "Volkswagen Group",
                Availability = InterfaceAvailability.NotConnected,
                StatusReason = "Ingen VAS 6154 hittades som USB/PnP-enhet."
            };
        }

        return new DiagnosticInterfaceDescriptor
        {
            Id = "vas6154",
            DisplayName = "VAS 6154",
            Technology = "VAS 6154",
            Vendor = "Volkswagen Group",
            LibraryPath = match.DeviceId,
            Availability = InterfaceAvailability.DevicePresent,
            StatusReason = $"Enhet hittad: {match.Name}. Kommunikation är inte verifierad (fas 5)."
        };
    }
}
