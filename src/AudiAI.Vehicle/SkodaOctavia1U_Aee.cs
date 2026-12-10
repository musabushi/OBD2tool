using AudiAI.Core.Models;

namespace AudiAI.Vehicle;

/// <summary>
/// Skoda Octavia 1U, modellår 1998, 1.8T AEH, manuell växellåda.
/// Endast specifikationer; ingen VIN är satt eftersom inget har lästs från fordon.
/// </summary>
public static class SkodaOctavia1U_Aee
{
    public const string ProfileKey = "skoda-octavia-1u-1998-aee";

    public static VehicleProfile Create() => new()
    {
        Manufacturer = "Skoda",
        Model = "Octavia 1U",
        ModelYear = 1998,
        Engine = "1.8T",
        EngineCode = "AEH",
        FuelType = "Bensin",
        Transmission = "Manuell",
        Sensors = ObdSensorCatalogue.Create()
    };
}
