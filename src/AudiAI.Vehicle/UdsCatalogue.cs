using AudiAI.Core.Models;

namespace AudiAI.Vehicle;

/// <summary>
/// Read-only UDS addresses and data identifiers for the A3 8P. Every address is a common
/// VAG value that still has to be verified against the car; nothing here proves that an ECU
/// answers or that a DID exists. No write services are catalogued.
/// </summary>
public static class UdsCatalogue
{
    private const string Unverified = "Vanlig VAG-adress – verifieras mot bilen";

    /// <summary>Physical request addresses: engine, gearbox and brakes/ABS.</summary>
    public static IReadOnlyList<UdsEcuAddress> Ecus { get; } =
    [
        new(0x7E0, "Motor", Unverified),
        new(0x7E1, "Växellåda", Unverified),
        new(0x7E2, "Bromsar/ABS", Unverified),
    ];

    /// <summary>Read-only data identifiers. Only 0x22 ReadDataByIdentifier is used.</summary>
    public static IReadOnlyList<UdsDid> Dids { get; } =
    [
        new(0xF190, "vehicle.vin", "VIN (UDS)"),
    ];
}
