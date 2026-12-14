using AudiAI.Core.Models;

namespace AudiAI.App.Controls;

/// <summary>
/// ECU supply voltage gauge. Defaults for 12V systems (10–16V, warning 10.0–11.5V).
/// When a VehicleProfile indicates 48V mild-hybrid or electric, switches to 40–60V, warning 40–46V.
/// </summary>
public class VoltageGauge : GaugeBase
{
    public VoltageGauge()
    {
        ApplyDefaults();
    }

    /// <summary>
    /// Applies vehicle-specific defaults based on the electrical system voltage.
    /// </summary>
    public void ApplyDefaults(VehicleProfile? profile = null)
    {
        Title = "ECU-SPÄNNING";
        Unit = "V";

        bool is48V = profile?.FuelType?.Contains("hybrid", StringComparison.OrdinalIgnoreCase) == true
                  || profile?.FuelType?.Contains("48V", StringComparison.OrdinalIgnoreCase) == true
                  || profile?.FuelType?.Contains("mild hybrid", StringComparison.OrdinalIgnoreCase) == true
                  || profile?.EngineCode?.Contains("48V", StringComparison.OrdinalIgnoreCase) == true;

        if (is48V)
        {
            Minimum = 40.0;
            Maximum = 60.0;
            MajorTickInterval = 5.0;
            MinorTickInterval = 1.0;
            WarningRangeStart = 40.0;
            WarningRangeEnd = 46.0;
        }
        else
        {
            // Standard 12V system
            Minimum = 10.0;
            Maximum = 16.0;
            MajorTickInterval = 1.0;
            MinorTickInterval = 0.2;
            WarningRangeStart = 10.0;
            WarningRangeEnd = 11.5;
        }
    }
}