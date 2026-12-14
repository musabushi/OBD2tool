using AudiAI.Core.Models;

namespace AudiAI.App.Controls;

/// <summary>
/// Engine RPM gauge. Defaults for petrol engines (0–8000 rpm, warning 6000–8000).
/// When a VehicleProfile with diesel engine is provided, switches to 0–6000 rpm, warning 4500–6000.
/// </summary>
public class RpmGauge : GaugeBase
{
    public RpmGauge()
    {
        ApplyDefaults();
    }

    /// <summary>
    /// Applies vehicle-specific defaults based on the engine type.
    /// Called when the gauge is loaded or when a profile is explicitly applied.
    /// </summary>
    public void ApplyDefaults(VehicleProfile? profile = null)
    {
        Title = "MOTORVARVTAL";
        Unit = "rpm";
        Minimum = 0;
        MajorTickInterval = 1000;
        MinorTickInterval = 200;

        bool isDiesel = profile?.EngineCode?.StartsWith("D", StringComparison.OrdinalIgnoreCase) == true
                     || profile?.FuelType?.Contains("diesel", StringComparison.OrdinalIgnoreCase) == true
                     || profile?.FuelType?.Contains("Diesel", StringComparison.OrdinalIgnoreCase) == true;

        if (isDiesel)
        {
            Maximum = 6000;
            WarningRangeStart = 4500;
            WarningRangeEnd = 6000;
        }
        else
        {
            // Petrol / default
            Maximum = 8000;
            WarningRangeStart = 6000;
            WarningRangeEnd = 8000;
        }
    }
}