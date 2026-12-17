using System.Text;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.Pdu;

internal static class KwpIdentificationParser
{
    // Phase 5B and the matching ODIS record qualify only this part/software layout.
    internal static KwpIdentificationResult Parse(byte[] payload, KwpResponseEvidence evidence)
    {
        var data = payload.AsSpan();
        if (data is not [0x5A, 0x9B, ..] || data.Length < 48)
        {
            return new(DiagnosticReadFailure.InvalidResponse, "Ogiltigt eller ofullständigt KWP-identifieringssvar.",
                Evidence: evidence, Payload: payload);
        }

        var part = data.Slice(2, 11);
        var software = data.Slice(14, 4);
        var component = data.Slice(28, 7);
        if (data.Length != 48 || !part.SequenceEqual("06A906033EH"u8) ||
            !software.SequenceEqual("9429"u8) || !component.SequenceEqual("SIMOS71"u8))
        {
            return new(DiagnosticReadFailure.Unsupported, "Korrelerat KWP-svar med en okvalificerad postlayout.",
                Evidence: evidence, Payload: payload);
        }

        return new(DiagnosticReadFailure.None, string.Empty,
            new(Encoding.ASCII.GetString(part), Encoding.ASCII.GetString(component),
                Encoding.ASCII.GetString(software)), evidence, payload);
    }
}
