using AudiAI.Core.Models;

namespace AudiAI.Vehicle;

/// <summary>
/// Audi A4 B6, modellår 2001, 2.4 V6 AVL, manuell växellåda.
/// Endast specifikationer; ingen VIN är satt eftersom inget har lästs från fordon.
/// </summary>
public static class AudiA4B6_Avl
{
    public const string ProfileKey = "audi-a4-b6-2001-avl";

    public static VehicleProfile Create() => new()
    {
        Manufacturer = "Audi",
        Model = "A4 B6",
        ModelYear = 2001,
        Engine = "2.4 V6",
        EngineCode = "AVL",
        FuelType = "Bensin",
        Transmission = "Manuell",
        Sensors = ObdSensorCatalogue.Create()
    };
}
