namespace AudiAI.Core.ObdII;

/// <summary>Status för batterispänningsmätningen (ECU PID 0x42) på instrumentpanelen.</summary>
public enum BatteryVoltageStatus
{
    /// <summary>Ett färskt svar från ECU:n finns.</summary>
    Live,

    /// <summary>Ingen öppen diagnostiksession; inget skickades till fordonet.</summary>
    Disconnected,

    /// <summary>ECU:n svarade negativt (PID 0x42 stöds inte).</summary>
    Unsupported,

    /// <summary>Timeout eller annat kommunikationsfel.</summary>
    Error
}

/// <summary>
/// Resultat av en read-only batterispänningsläsning (Mode 01, PID 0x42).
/// <see cref="Volts"/> är bara satt när <see cref="Status"/> är <see cref="BatteryVoltageStatus.Live"/>,
/// så ett gammalt värde aldrig kan visas som aktuellt.
/// </summary>
public sealed record BatteryVoltageResult(
    BatteryVoltageStatus Status,
    double? Volts,
    string Message,
    DateTimeOffset ReadAtUtc)
{
    public static BatteryVoltageResult Live(double volts) =>
        new(BatteryVoltageStatus.Live, volts, string.Empty, DateTimeOffset.UtcNow);

    public static BatteryVoltageResult Disconnected() =>
        new(BatteryVoltageStatus.Disconnected, null, "Ingen öppen session.", DateTimeOffset.UtcNow);

    public static BatteryVoltageResult Unsupported(string message) =>
        new(BatteryVoltageStatus.Unsupported, null, message, DateTimeOffset.UtcNow);

    public static BatteryVoltageResult Error(string message) =>
        new(BatteryVoltageStatus.Error, null, message, DateTimeOffset.UtcNow);
}
