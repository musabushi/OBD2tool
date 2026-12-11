namespace AudiAI.AI.Rules;

/// <summary>
/// Generic OBD-II heuristics, not Audi A3 8P BGU-specific facts. They are deliberately
/// conservative and every use is shown to the user as evidence.
/// </summary>
public static class RuleThresholds
{
    /// <summary>Fuel trim above this percentage counts as lean.</summary>
    public const double LeanTrimPercent = 10.0;

    /// <summary>Fuel trim above this percentage is a strong lean indicator.</summary>
    public const double StrongLeanTrimPercent = 15.0;

    /// <summary>Control-module voltage below this value is reported as an observation.</summary>
    public const double LowBatteryVolts = 11.8;

    /// <summary>Coolant below this temperature means the engine is not at operating temperature.</summary>
    public const double ColdCoolantCelsius = 70.0;

    /// <summary>Intake air above this value is implausible and points at the sensor circuit.</summary>
    public const double HighIatCelsius = 80.0;

    /// <summary>Intake air below this value is implausible and points at the sensor circuit.</summary>
    public const double LowIatCelsius = -40.0;

    /// <summary>Engine load above this percentage supports fuel-delivery stress.</summary>
    public const double HighLoadPercent = 40.0;
}
