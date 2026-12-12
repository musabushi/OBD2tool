using AudiAI.Core.Models;

namespace AudiAI.Vehicle;

/// <summary>
/// Read-only UDS addresses and data identifiers for the A3 8P (PQ35 platform).
/// Based on VCDS control module list (MECHANICS.md) mapped to physical CAN request IDs.
/// Every address is a common VAG value that still has to be verified against the car;
/// nothing here proves that an ECU answers or that a DID exists. No write services are catalogued.
/// </summary>
public static class UdsCatalogue
{
    private const string Unverified = "Vanlig VAG-adress (VCDS-block) – verifieras mot bilen";

    /// <summary>Physical request addresses for the A3 8P (PQ35 platform).</summary>
    /// <remarks>
    /// Mapping from VCDS block number to physical CAN request ID (0x7E0–0x7EF).
    /// Some VCDS blocks share a physical address; the gateway (19) routes to the correct ECU.
    /// </remarks>
    public static IReadOnlyList<UdsEcuAddress> Ecus { get; } =
    [
        // Powertrain (0x7E0–0x7E1)
        new(0x7E0, "01 – Motor", Unverified),
        new(0x7E1, "02 – Växellåda", Unverified),
        new(0x7EB, "11 – Motor II", Unverified),
        new(0x7EF, "21 – Motor III / Batteri 2", Unverified),

        // Chassis (0x7E2–0x7E4)
        new(0x7E2, "03 – Bromsar/ABS/ESP", Unverified),
        new(0x7E3, "04 – Styrvinkel / 44 – Styrhjälpsassist / 74 – Chassi Control", Unverified),
        new(0x7E4, "05 – Acc/Start Auth / 34 – Nivåreglering", Unverified),

        // Body / Comfort (0x7E5–0x7ED)
        new(0x7E5, "06 – Sitsminne Passagerare / 35 – Central Lås / 46 – Central Comfort", Unverified),
        new(0x7E6, "16 – Ratt / 36 – Sitsminne Förrare / 47 – Ljudsystem", Unverified),
        new(0x7E7, "37 – Navigation / 56 – Radio", Unverified),
        new(0x7E8, "08 – Klimatautomat / 18 – Extra Värme / 57 – TV-tuner", Unverified),
        new(0x7E9, "09 – Central El / 45 – Interiörövervakning / 62 – Dörr Bakre Vänster", Unverified),
        new(0x7EA, "72 – Dörr Bakre Höger", Unverified),
        new(0x7EB, "13 – Distansreglering (ACC)", Unverified), // shared with 0x7EB
        new(0x7EC, "76 – Parkeringsassistent", Unverified),
        new(0x7ED, "19 – CAN Gateway / 65 – Däcktryck / 77 – Telefon / 75 – Telematik", Unverified),

        // Safety / Gateway (0x7F0–0x7F3)
        new(0x7F0, "19 – CAN Gateway (fysisk 0x7F0 vid diagnostik)", Unverified),
        new(0x7F1, "15 – SRS/Krockkuddar", Unverified),
        new(0x7F2, "17 – Instrument/Kombiinstrument", Unverified),
        new(0x7F3, "25 – Immobilizer", Unverified),

        // Additional VCDS blocks (PQ35)
        new(0x7EF, "61 – Batterireglering", Unverified),

        // OBD-II functional (broadcast)
        new(0x7DF, "33 – OBD-II (funktionell adress)", Unverified),
    ];

    /// <summary>Read-only data identifiers. Only 0x22 ReadDataByIdentifier is used.</summary>
    public static IReadOnlyList<UdsDid> Dids { get; } =
    [
        new(0xF190, "vehicle.vin", "VIN (UDS)"),
        new(0xF191, "vehicle.manufacturer", "Tillverkare"),
        new(0xF192, "vehicle.manufacturer_ecu_sw", "ECU mjukvaruversion"),
        new(0xF193, "vehicle.system_name", "Systemnamn"),
        new(0xF194, "vehicle.system_supplier", "Systemleverantör"),
        new(0xF195, "vehicle.ecu_hw_version", "ECU hårdvaruversion"),
        new(0xF196, "vehicle.ecu_sw_version", "ECU mjukvaruversion (detaljerad)"),
        new(0xF197, "vehicle.ecu_serial", "ECU serienummer"),
        new(0xF198, "vehicle.ecu_sw_version_date", "ECU mjukvarudatum"),
        new(0xF199, "vehicle.ecu_hw_version_date", "ECU hårdvarudatum"),
    ];
}
