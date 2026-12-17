using AudiAI.Core.Models;

namespace AudiAI.Vehicle;

/// <summary>
/// The initial vehicle profile: Audi A3 8P, model year 2007, 1.6 MPI BGU, manual transmission.
/// Contains specifications only. No VIN is set because none has been read from a vehicle.
/// </summary>
public static class AudiA3_8P_Bgu
{
    public const string ProfileKey = "audi-a3-8p-2007-bgu";

    public static VehicleProfile Create() => new()
    {
        Manufacturer = "Audi",
        Model = "A3 8P",
        Platform = "PQ35",
        ModelYear = 2007,
        Engine = "1.6 MPI",
        EngineCode = "BGU",
        FuelType = "Bensin",
        Transmission = "Manuell",
        Sensors = ObdSensorCatalogue.Create()
    };
}
