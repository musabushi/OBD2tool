using AudiAI.Core.Models;

namespace AudiAI.App.Controls;

/// <summary>Neutral display scale. A fuel name or engine code cannot establish warning thresholds.</summary>
public class RpmGauge : GaugeBase
{
    public RpmGauge() => ApplyDefaults();

    public void ApplyDefaults(VehicleProfile? profile = null)
    {
        Title = "MOTORVARVTAL";
        Unit = "rpm";
        Minimum = 0;
        Maximum = 8000;
        MajorTickInterval = 1000;
        MinorTickInterval = 200;
        WarningRangeStart = WarningRangeEnd = null;
        CriticalRangeStart = CriticalRangeEnd = null;
    }
}
