using System;
using System.Collections.Generic;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Parses a raw OBD-II response payload (positive or negative) into an
/// <see cref="ObdIIResult"/>. Shared by every transport so all interfaces behave the same.
/// </summary>
internal static class ObdResponseParser
{
    internal static bool MatchesCanDtcResponse(byte mode, ReadOnlySpan<byte> payload) =>
        payload.Length >= 2 && payload[0] == (mode | 0x40) && payload.Length == 2 + payload[1] * 2;

    internal static ObdIIResult ParseCanDtcs(byte[] payload, byte mode, int? responderCanId = null)
    {
        if (payload is [0x7F, var service, var code] && service == mode)
        {
            return NegativeResponse(code, service);
        }
        if (!MatchesCanDtcResponse(mode, payload))
        {
            return ObdIIResult.Failed("Ogiltig tjänst, längd eller DTC-antal i OBD-svaret.",
                DiagnosticReadFailure.InvalidResponse);
        }

        return ObdIIResult.Ok(new ObdIIResponse(payload[0], 0, payload[2..])
        {
            DtcCount = payload[1],
            ResponderCanId = responderCanId
        });
    }

    internal static ObdIIResult Parse(IReadOnlyList<byte> payload, byte requestMode, int? responderCanId = null)
    {
        if (payload.Count < 2)
        {
            return ObdIIResult.Failed("Response too short.");
        }

        if (payload[0] == 0x7F)
        {
            if (payload.Count >= 3)
            {
                return NegativeResponse(payload[2], payload[1]);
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

        return ObdIIResult.Ok(new ObdIIResponse(payload[0], payload[1], data)
        {
            ResponderCanId = responderCanId
        });
    }

    private static ObdIIResult NegativeResponse(byte code, byte service)
    {
        var message = $"NRC 0x{code:X2} for service 0x{service:X2}.";
        return code is 0x11 or 0x12
            ? ObdIIResult.NotSupported(message)
            : ObdIIResult.Failed(message, DiagnosticReadFailure.NegativeResponse);
    }
}
