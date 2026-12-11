namespace AudiAI.Core.Models;

/// <summary>
/// A physical UDS request address on the CAN bus (for example 0x7E0 for the engine ECU).
/// The response arrives on <c>CanId + 8</c>. Addresses are common VAG values, not yet
/// confirmed against this specific vehicle.
/// </summary>
public sealed record UdsEcuAddress(int CanId, string Name, string Note);

/// <summary>A read-only UDS data identifier from the catalogue.</summary>
public sealed record UdsDid(ushort Did, string Key, string Name);
