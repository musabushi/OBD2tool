using System.Windows.Controls;
using AudiAI.Core.Models;

namespace AudiAI.App.Controls;

/// <summary>
/// Coolant temperature gauge. Default range −40°C to 140°C.
/// Warning range 100–115°C, critical range 115–140°C.
/// </summary>
public class CoolantGauge : GaugeBase
{
    public CoolantGauge()
    {
        ApplyDefaults();
    }

    /// <summary>
    /// Applies defaults. Coolant ranges are generally consistent across vehicle types.
    /// </summary>
    public void ApplyDefaults(VehicleProfile? profile = null)
    {
        Title = "KYLVÄTSKA";
        Unit = "°C";
        Minimum = -40;
        Maximum = 140;
        MajorTickInterval = 20;
        MinorTickInterval = 5;
        WarningRangeStart = 100;
        WarningRangeEnd = 115;
        CriticalRangeStart = 115;
        CriticalRangeEnd = 140;

        // Coolant ranges are fairly universal; no profile-specific overrides needed currently.
        // If future profiles specify different thermostat opening temps, adjust here.
    }
}