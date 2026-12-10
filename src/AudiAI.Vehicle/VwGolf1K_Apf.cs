using AudiAI.Core.Models;

namespace AudiAI.Vehicle;

/// <summary>
/// Volkswagen Golf 1K, modellår 2003, 1.6 MPI APF, manuell växellåda.
/// Endast specifikationer; ingen VIN är satt eftersom inget har lästs från fordon.
/// </summary>
public static class VwGolf1K_Apf
{
    public const string ProfileKey = "vw-golf-1k-2003-apf";

    public static VehicleProfile Create() => new()
    {
        Manufacturer = "Volkswagen",
        Model = "Golf 1K",
        ModelYear = 2003,
        Engine = "1.6 MPI",
        EngineCode = "APF",
        FuelType = "Bensin",
        Transmission = "Manuell",
        Sensors = ObdSensorCatalogue.Create()
    };
}
