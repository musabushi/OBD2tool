using System.Collections.Generic;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Parses a raw OBD-II response payload (positive or negative) into an
/// <see cref="ObdIIResult"/>. Shared by every transport so all interfaces behave the same.
/// </summary>
internal static class ObdResponseParser
{
    internal static ObdIIResult Parse(IReadOnlyList<byte> payload, byte requestMode)
    {
        if (payload.Count < 2)
        {
            return ObdIIResult.Failed("Response too short.");
        }

        if (payload[0] == 0x7F)
        {
            if (payload.Count >= 3)
            {
                return ObdIIResult.NotSupported($"NRC 0x{payload[2]:X2} for service 0x{payload[1]:X2}.");
            }

            return ObdIIResult.NotSupported("Negative response without NRC.");
        }

        var expectedMode = (byte)(requestMode | 0x40);
        if (payload[0] != expectedMode)
        {
            return ObdIIResult.Failed(
                $"Unexpected response mode 0x{payload[0]:X2} (expected 0x{expectedMode:X2}).");
        }

        var data = new byte[payload.Count - 2];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = payload[2 + i];
        }

        return ObdIIResult.Ok(new ObdIIResponse(payload[0], payload[1], data));
    }
}
