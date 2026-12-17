using AudiAI.Communication.Usb;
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

    /// <summary>
    /// The VAS 6154A that was tested enumerates as a USB RNDIS network adapter, whose display name
    /// happened to contain "VAS6154". Matching the hardware id as well keeps detection working when
    /// the display name is localised, renamed or shown as a generic "USB-enhet".
    /// </summary>
    private static readonly string[] DeviceIdMarkers =
    [
        @"VID_103A&PID_6154"
    ];

    private readonly IPnpDeviceEnumerator _enumerator;
    private readonly IUsbDevicePathResolver _usbPathResolver;

    public Vas6154Detector(IPnpDeviceEnumerator enumerator, IUsbDevicePathResolver? usbPathResolver = null)
    {
        _enumerator = enumerator ?? throw new ArgumentNullException(nameof(enumerator));
        _usbPathResolver = usbPathResolver ?? new SetupApiUsbDevicePathResolver();
    }

    public DiagnosticInterfaceDescriptor Detect()
    {
        var matches = _enumerator.GetDevices().Where(device =>
            NameMarkers.Any(marker => device.Name.Contains(marker, StringComparison.OrdinalIgnoreCase)) ||
            DeviceIdMarkers.Any(marker => device.DeviceId.Contains(marker, StringComparison.OrdinalIgnoreCase))).ToArray();
        var match = matches.FirstOrDefault();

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
            UsbDevicePath = _usbPathResolver.ResolveDevicePath(match.DeviceId),
            HasUnambiguousVasUsbDevice = matches.Length == 1 &&
                match.Status.Equals("OK", StringComparison.OrdinalIgnoreCase) &&
                match.DeviceId.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) &&
                DeviceIdMarkers.Any(marker => match.DeviceId.Contains(marker, StringComparison.OrdinalIgnoreCase)),
            Availability = InterfaceAvailability.DevicePresent,
            StatusReason = $"Enhet hittad: {match.Name}. Kommunikation är inte verifierad (fas 5)."
        };
    }
}
