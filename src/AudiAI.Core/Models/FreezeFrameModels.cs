namespace AudiAI.Core.Models;

/// <summary>
/// A single PID value captured in a Mode 02 freeze frame.
/// </summary>
/// <param name="Pid">PID byte (e.g., 0x0C for RPM).</param>
/// <param name="Name">Human-readable name (e.g., "Motorvarvtal").</param>
/// <param name="Value">Decoded value (e.g., 2500.0).</param>
/// <param name="Unit">Unit of measurement (e.g., "rpm").</param>
/// <param name="Source">Source description (e.g., "PID 0x0C").</param>
public readonly record struct FreezeFramePid(
    byte Pid,
    string Name,
    double Value,
    string Unit,
    string Source);

/// <summary>
/// Complete freeze frame data for a single DTC.
/// </summary>
/// <param name="DtcCode">The DTC that triggered this freeze frame (e.g., "P0301").</param>
/// <param name="PidValues">List of captured PID values at the moment the DTC was set.</param>
public readonly record struct FreezeFrameData(
    string DtcCode,
    IReadOnlyList<FreezeFramePid> PidValues);