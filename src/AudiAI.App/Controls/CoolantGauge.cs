using AudiAI.Core.Models;

namespace AudiAI.App.Controls;

/// <summary>Neutral display scale. A fuel name or engine code cannot establish warning thresholds.</summary>
public class CoolantGauge : GaugeBase
{
    public CoolantGauge() => ApplyDefaults();

    public void ApplyDefaults(VehicleProfile? profile = null)
    {
        Title = "KYLVÄTSKA";
        Unit = "°C";
        Minimum = -40;
        Maximum = 140;
        MajorTickInterval = 20;
        MinorTickInterval = 5;
        WarningRangeStart = WarningRangeEnd = null;
        CriticalRangeStart = CriticalRangeEnd = null;
    }
}
