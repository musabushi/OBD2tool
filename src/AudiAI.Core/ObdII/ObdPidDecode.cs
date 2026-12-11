namespace AudiAI.Core.ObdII;

/// <summary>
/// How a Mode 01 PID's data bytes are decoded. Most PIDs are linear (raw * scale + offset);
/// a few have a fixed special format that the generic linear decode would get wrong.
/// </summary>
public enum ObdPidDecode
{
    /// <summary>Big-endian raw value: value = raw * Scale + Offset (handles 1–2 byte linear PIDs).</summary>
    Linear,

    /// <summary>O2 sensor PIDs 0x14–0x1B: byte A is the equivalence ratio, byte B is voltage = B * 0.005 V.</summary>
    O2SensorVoltage,

    /// <summary>Single status/lookup byte returned as a numeric code (PIDs 0x03, 0x1C, 0x51).</summary>
    LookupByte,

    /// <summary>Relative fuel pressure PID 0x26: value = A * 3 kPa.</summary>
    FuelPressureRel
}
