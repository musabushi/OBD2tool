namespace AudiAI.Core.Models;

/// <summary>
/// Read-only description of a discovered diagnostic interface.
/// Produced by interface discovery; never implies that hardware communication works.
/// </summary>
public sealed record DiagnosticInterfaceDescriptor
{
    /// <summary>Stable identifier, for example <c>j2534:MongoosePro JLR</c>.</summary>
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>Transport family, for example "J2534", "VAS 6154", or "ELM327".</summary>
    public required string Technology { get; init; }

    public string Vendor { get; init; } = string.Empty;

    /// <summary>Absolute path to the vendor driver, when known.</summary>
    public string? LibraryPath { get; init; }

    /// <summary>WinUSB device path for USB-connected interfaces (e.g., VAS 6154), when known.</summary>
    public string? UsbDevicePath { get; init; }

    /// <summary>One healthy VAS USB candidate in Windows. Runtime module selection is also required.</summary>
    public bool HasUnambiguousVasUsbDevice { get; init; }

    /// <summary>ELM327 serial port with VID/PID or name marker detected.</summary>
    public bool HasUnambiguousElm327Serial { get; init; }

    /// <summary>ELM327 Bluetooth Classic device with name marker detected.</summary>
    public bool HasUnambiguousElm327Bluetooth { get; init; }

    /// <summary>ELM327 BLE device with name marker detected.</summary>
    public bool HasUnambiguousElm327Ble { get; init; }

    public TransportBitness Bitness { get; init; } = TransportBitness.Unknown;

    public InterfaceAvailability Availability { get; init; } = InterfaceAvailability.NotInstalled;

    /// <summary>Human readable explanation of <see cref="Availability"/>.</summary>
    public string StatusReason { get; init; } = string.Empty;
}
