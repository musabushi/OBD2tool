using System.Globalization;

namespace AudiAI.App.Services;

/// <summary>Charge level shown by the battery gauge in the window's top-right corner.</summary>
public enum BatteryGaugeState
{
    /// <summary>No open session or no reading yet.</summary>
    NoSession,

    /// <summary>Below ~11.8 V: battery/connection looks bad.</summary>
    Critical,

    /// <summary>~11.8-12.4 V: low but plausible with ignition off.</summary>
    Low,

    /// <summary>Above ~12.4 V: healthy.</summary>
    Ok
}

/// <summary>Everything the battery gauge in the corner needs for one refresh.</summary>
public sealed record BatteryGaugeSnapshot(
    string VoltageText,
    double FillFraction,
    BatteryGaugeState State);

/// <summary>
/// Pure mapping from a READ_VBATT reading (millivolts) to what the corner gauge shows.
/// Kept free of WPF so it is unit-testable; the view binds the snapshot's fields.
/// </summary>
public static class BatteryGauge
{
    // Display range for the fill: 10.0 V empty, 14.4 V full.
    private const double MinVolts = 10.0;
    private const double MaxVolts = 14.4;

    private const double CriticalVolts = 11.8;
    private const double OkVolts = 12.4;

    public static BatteryGaugeSnapshot Compute(int? millivolts)
    {
        if (millivolts is null or <= 0)
        {
            return new BatteryGaugeSnapshot("–", 0.0, BatteryGaugeState.NoSession);
        }

        var volts = millivolts.Value / 1000.0;
        var fraction = Math.Clamp((volts - MinVolts) / (MaxVolts - MinVolts), 0.0, 1.0);
        var state = volts < CriticalVolts
            ? BatteryGaugeState.Critical
            : volts < OkVolts
                ? BatteryGaugeState.Low
                : BatteryGaugeState.Ok;

        // Swedish UI: decimal comma, one decimal.
        var text = volts.ToString("0.0", CultureInfo.GetCultureInfo("sv-SE")) + " V";
        return new BatteryGaugeSnapshot(text, fraction, state);
    }
}
