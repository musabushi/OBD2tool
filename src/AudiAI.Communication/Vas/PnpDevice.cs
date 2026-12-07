namespace AudiAI.Communication.Vas;

/// <summary>A Plug and Play device as reported by Windows.</summary>
public sealed record PnpDevice(string Name, string DeviceId, string Status);
