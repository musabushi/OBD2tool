using AudiAI.Core.Models;

namespace AudiAI.Vehicle;

/// <summary>
/// Seat Leon 1M, modellår 2000, 1.8T 20V AQA, manuell växellåda.
/// Endast specifikationer; ingen VIN är satt eftersom inget har lästs från fordon.
/// </summary>
public static class SeatLeon1M_Ayz
{
    public const string ProfileKey = "seat-leon-1m-2000-ayz";

    public static VehicleProfile Create() => new()
    {
        Manufacturer = "Seat",
        Model = "Leon 1M",
        ModelYear = 2000,
        Engine = "1.8T 20V",
        EngineCode = "AQA",
        FuelType = "Bensin",
        Transmission = "Manuell",
        Sensors = ObdSensorCatalogue.Create()
    };
}
