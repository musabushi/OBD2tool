using AudiAI.Core.Models;

namespace AudiAI.Vehicle;

/// <summary>
/// Audi A3 8P, model year 2007, 1.6 MPI BSE, manual transmission.
/// Contains catalogue specifications only. No VIN is set because none has been read from a vehicle.
/// ECU 01 (Engine Electronics) identified via ODIS Service 26.0.1 as SIMOS71 1.6l 2V,
/// part number 06A906033EH, hardware revision H03, software version 9429.
/// Transport: KWP2000/TP2.0 over CAN (DLC 6/14) per VW D-PDU OS 34.0.0 resource VAS6154_TP20_CAN1_HS_OBD6_14.
/// </summary>
public static class AudiA3_8P_Bse
{
    public const string ProfileKey = "audi-a3-8p-2007-bse";

    public static VehicleProfile Create() => new()
    {
        Manufacturer = "Audi",
        Model = "A3 8P",
        Platform = "PQ35",
        ModelYear = 2007,
        Engine = "1.6 MPI",
        EngineCode = "BSE",
        FuelType = "Bensin",
        Transmission = "Manuell",
        Sensors = ObdSensorCatalogue.Create()
    };
}