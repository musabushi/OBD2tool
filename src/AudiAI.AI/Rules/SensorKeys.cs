namespace AudiAI.AI.Rules;

/// <summary>
/// Stable keys for the sensor definitions the rules depend on. They must match
/// <c>ObdSensorCatalogue</c>; a rule never reads a sensor by display name.
/// </summary>
public static class SensorKeys
{
    public const string Rpm = "engine.rpm";

    public const string Coolant = "engine.coolant.temperature";

    public const string IntakeAir = "engine.intake.air.temperature";

    public const string ShortTrim = "fuel.trim.short.bank1";

    public const string LongTrim = "fuel.trim.long.bank1";

    public const string Map = "engine.manifold.pressure";

    public const string Maf = "engine.maf";

    public const string Load = "engine.load";

    public const string O2Upstream = "o2.bank1.sensor1.voltage";

    public const string O2Downstream = "o2.bank1.sensor2.voltage";

    public const string Battery = "electrical.control.module.voltage";

    public const string Speed = "vehicle.speed";

    /// <summary>Swedish display name for an observation or a missing-evidence message.</summary>
    public static string DisplayName(string key) => key switch
    {
        Rpm => "Motorvarvtal",
        Coolant => "Kylvätsketemperatur",
        IntakeAir => "Insugslufttemperatur",
        ShortTrim => "Korttidsbränsletrim",
        LongTrim => "Långtidsbränsletrim",
        Map => "Insugstryck",
        Maf => "Luftmassemätare",
        Load => "Motorbelastning",
        O2Upstream => "Främre lambdasond",
        O2Downstream => "Bakre lambdasond",
        Battery => "Styrdonsspänning",
        Speed => "Fordonshastighet",
        _ => key
    };
}
