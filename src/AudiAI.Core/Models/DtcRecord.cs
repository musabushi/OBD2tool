namespace AudiAI.Core.Models;

public enum DtcStatus
{
    Unknown = 0,
    Stored = 1,
    Pending = 2,
    Permanent = 3
}

/// <summary>
/// A diagnostic trouble code as read from a vehicle. Phase 1 never produces instances from
/// hardware; the type exists so later phases have a single shape to fill.
/// </summary>
public sealed record DtcRecord
{
    public required string Code { get; init; }

    public string Description { get; init; } = string.Empty;

    public DtcStatus Status { get; init; } = DtcStatus.Unknown;

    public byte? UdsStatusByte { get; init; }

    public string? UdsStatusHex => UdsStatusByte is { } status ? $"0x{status:X2}" : null;

    public string? Ecu { get; init; }

    public DateTimeOffset? DetectedUtc { get; init; }
}
