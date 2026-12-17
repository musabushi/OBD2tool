using AudiAI.Core.Models;

namespace AudiAI.App.Controls;

/// <summary>Neutral display scale. A fuel name or engine code cannot establish warning thresholds.</summary>
public class VoltageGauge : GaugeBase
{
    public VoltageGauge() => ApplyDefaults();

    public void ApplyDefaults(VehicleProfile? profile = null)
    {
        Title = "ECU-SPÄNNING";
        Unit = "V";
        Minimum = 10;
        Maximum = 16;
        MajorTickInterval = 1;
        MinorTickInterval = 0.2;
        WarningRangeStart = WarningRangeEnd = null;
        CriticalRangeStart = CriticalRangeEnd = null;
    }
}
