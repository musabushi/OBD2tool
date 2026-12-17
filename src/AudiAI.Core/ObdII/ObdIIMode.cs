namespace AudiAI.Core.ObdII;

/// <summary>OBD-II service mode identifiers (ISO 15031-5 / SAE J1979).</summary>
public static class ObdIIMode
{
    /// <summary>Live data and available PIDs.</summary>
    public const byte ShowCurrentData = 0x01;

    /// <summary>Freeze frame data.</summary>
    public const byte ShowFreezeFrameData = 0x02;

    /// <summary>Confirmed diagnostic trouble codes.</summary>
    public const byte ShowConfirmedDTCs = 0x03;

    /// <summary>Pending diagnostic trouble codes.</summary>
    public const byte ShowPendingDTCs = 0x07;

    public static bool IsDtcRead(byte mode) => mode is ShowConfirmedDTCs or ShowPendingDTCs;

    /// <summary>Vehicle information (VIN, calibration IDs).</summary>
    public const byte RequestVehicleInformation = 0x09;

    /// <summary>Response prefix: response byte = mode | 0x40.</summary>
    public const byte ResponsePrefix = 0x40;
}
