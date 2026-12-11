using AudiAI.Core.ObdII;

namespace AudiAI.Core.Models;

/// <summary>
/// Whether the vehicle is known to support a sensor. In the discovery phase every sensor is
/// <see cref="Unknown"/> until the OBD-II support bitmap has actually been read from the car.
/// </summary>
public enum SensorSupportState
{
    Unknown = 0,
    Supported = 1,
    Unsupported = 2
}

/// <summary>
/// A sensor definition. It describes how a value would be decoded; it does not claim the value
/// exists on a specific vehicle and it never stores a measured value.
/// </summary>
public sealed record SensorDefinition
{
    /// <summary>Stable key, for example <c>engine.rpm</c>.</summary>
    public required string Key { get; init; }

    public required string DisplayName { get; init; }

    public required string Unit { get; init; }

    /// <summary>Where the value would come from, for example "OBD-II Mode 01 PID 0x0C".</summary>
    public required string Source { get; init; }

    /// <summary>Standard OBD-II mode 01 PID, or <c>null</c> when the value is not a mode 01 PID.</summary>
    public int? ObdPid { get; init; }

    /// <summary>Decoding: value = raw * Scale + Offset for <see cref="ObdPidDecode.Linear"/>.</summary>
    public double Scale { get; init; } = 1d;

    /// <summary>How the PID's data bytes are decoded. Linear PIDs use Scale/Offset; special PIDs ignore them.</summary>
    public ObdPidDecode Decode { get; init; } = ObdPidDecode.Linear;

    public double Offset { get; init; }

    public double? Minimum { get; init; }

    public double? Maximum { get; init; }

    public SensorSupportState Support { get; init; } = SensorSupportState.Unknown;
}
