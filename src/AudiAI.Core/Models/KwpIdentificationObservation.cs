using AudiAI.Core.ObdII;

namespace AudiAI.Core.Models;

public sealed record KwpEcuIdentification(string PartNumber, string Component, string SoftwareVersion);

/// <summary>Correlation reported by D-PDU. Bus arbitration IDs are not independently measured.</summary>
public sealed record KwpResponseEvidence(
    string Transport, byte LogicalAddress, uint ResourceId, uint CopHandle, uint Urid,
    TimeSpan ResponseTime, DateTimeOffset CapturedAtUtc);

/// <summary>Opaque response bytes are for in-memory qualification, never routine logging or persistence.</summary>
public sealed record KwpIdentificationResult(
    DiagnosticReadFailure Failure, string Message, KwpEcuIdentification? Identification = null,
    KwpResponseEvidence? Evidence = null, ReadOnlyMemory<byte> Payload = default,
    uint? NativeCode = null, byte? NegativeResponseCode = null)
{
    public bool Success => Failure == DiagnosticReadFailure.None && Identification is not null && Evidence is not null;
}

public sealed record KwpIdentificationObservation(
    Guid SessionId, string InterfaceId, bool IsSimulated, KwpEcuIdentification Identification,
    KwpResponseEvidence Evidence);
