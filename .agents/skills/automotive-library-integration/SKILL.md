---
name: automotive-library-integration
description: Integrera verifierade MIT-licensierade bibliotek (python-udsoncan, python-can-isotp, python-OBD) i DiagCore AI. Port till C#/.NET 10 med licenskompatibilitet.
activation:
  - Porting python-udsoncan UDS services to C#
  - Porting python-can-isotp ISO-TP stack to C#
  - Porting python-OBD PID database to C#
  - Evaluating license obligations for library integration
---

# automotive-library-integration (New R3)

## Activation Criteria
- Porting MIT-licensed automotive libraries to C#/.NET 10
- Evaluating license compliance for third-party code integration
- Adapting reference implementations to DiagCore architecture
- Ensuring no GPL/LGPL contamination in proprietary codebase

## Source-Backed Technical Knowledge (Verified 2026-12-13)

### Approved Libraries (MIT License — Free to Adapt)

| Library | Repo | Version/Commit | Key Files to Port | Port Status |
|---------|------|----------------|-------------------|-------------|
| **python-udsoncan** | https://github.com/pierre-rouleau/udsoncan | 2024, MIT | `services/`, `client.py`, `server.py`, `nrc.py`, `iso15765.py` | 🔄 Not started |
| **python-can-isotp** | https://github.com/pierre-rouleau/can-isotp | 2023, MIT | `params.py`, `socket.py`, `addressing.py` | 🔄 Not started |
| **python-OBD** | https://github.com/brendan-w/python-OBD | 2024, MIT | `sensors.py`, `OBDCommand.py`, `OBDResponse.py`, `protocols.py` | 🔄 Not started |

### License Compliance Requirements (per `docs/research/LICENSE-COMPATIBILITY.md`)

| Requirement | Action |
|-------------|--------|
| Preserve copyright notice | Add header to each ported file: `// Original: python-udsoncan/services/ReadDataByIdentifier.py, License: MIT (c) Pierre Rouleau` |
| Preserve license text | Include in `THIRD-PARTY-NOTICES.md` in repo root |
| State changes | Document adaptations in porting log |
| No GPL contamination | Verify no transitive GPL dependencies in source libs |

> **Verified**: All three libraries are pure Python with MIT license. No GPL dependencies found in their dependency trees.

### Libraries to Avoid (License Incompatible)

| Library | License | Use Case | Action |
|---------|---------|----------|--------|
| **python-can** | LGPL-3.0 | CAN interface abstraction | Reference only; use Microsoft.Extensions or native P/Invoke |
| **odxtools** | GPL-3.0 | ODX parsing | Reference format only; no code porting |
| **AndrOBD** | GPL-3.0 | VAG KWP1281/TP2.0 | Reference logic only; clean-room reimplementation |
| **OVMS** | GPL-3.0 | VAG vehicle modules | Reference logic only; clean-room reimplementation |
| **Scapy/Wireshark** | GPL-2.0 | Protocol dissectors | Reference only for test vectors |

### Porting Strategy: Clean Adaptation (Not Translation)

| Principle | Practice |
|-----------|----------|
| **Architecture over syntax** | Port concepts/state machines, not line-by-line translation |
| **C# idioms** | Use `async/await`, `record`, `pattern matching`, `Span<byte>` |
| **Layer separation** | Transport (ISO-TP) ↔ Service (UDS/OBD) ↔ Application |
| **Test vectors first** | Extract wire vectors from libs; implement against vectors |
| **DiagCore contracts** | Adapt to `ITransport`, `IDiagnosticService`, `OperationContext` |

## Recommended Implementation Workflows

### 1. Port python-can-isotp → `AudiAI.Communication.Transport.IsoTp`
```csharp
// Steps:
// 1. Define IsoTpParams record (BS, STmin, WFTmax, addressing mode, CAN IDs)
// 2. Port state machine: Idle → SendingFF → SendingCF / WaitingFC / Receiving
// 3. Implement SendAsync(payload) → handles segmentation, FC waiting
// 4. Implement ReceiveAsync(timeout) → handles reassembly, FC sending
// 5. Support Normal (11-bit), Extended (29-bit), Mixed addressing
// 6. Test vectors: FF+CF, FC.Wait, FC.Ovflw, BS=0, STmin variations
// 7. Integrate with ITransport interface for D-PDU/J2534 adapters
```

### 2. Port python-udsoncan UDS Services → `AudiAI.Communication.Uds.Services`
```csharp
// Priority services:
// - ReadDataByIdentifier (0x22) → core reading
// - ReadDTCByStatusMask (0x19/0x02) → DTC reading
// - DiagnosticSessionControl (0x10) → session management
// - SecurityAccess (0x27) → seed/key (future)
// - CommunicationControl (0x28) → control (future)

// Each service:
// 1. Request/Response record with validation
// 2. NRC handling → NegativeResponseException with NRC enum
// 3. ExecuteAsync(request, ITransport, CancellationToken)
// 4. Wire vector tests from ISO 14229-1
```

### 3. Port python-OBD PID Database → `AudiAI.Core.ObdII.ObdPidDatabase`
```csharp
// Steps:
// 1. Extract PID definitions from sensors.py → ObdPidDefinition records
//    Fields: Pid, Name, Formula (lambda), Unit, Min, Max, Description
// 2. Implement Decode(byte[] payload) → PhysicalValue per formula
// 3. Mode 01/02/09 command/response parsing
// 4. PID support bitmap (PID 0x00) handling
// 5. Test vectors: Known standard PID responses
```

## Relevant API Contracts (Target)

### ISO-TP Transport
```csharp
interface IIsoTpTransport : ITransport {
    IsoTpParams Params { get; }
    Task ConfigureAsync(IsoTpParams parameters);
    // ITransport methods:
    // Task<byte[]> SendAsync(byte[] payload, CancellationToken ct);
    // Task<byte[]> ReceiveAsync(TimeSpan timeout, CancellationToken ct);
}

record IsoTpParams(
    int TxCanId,
    int RxCanId,
    AddressingMode Mode,        // Normal, Extended, Mixed
    int BlockSize,              // 0 = unlimited
    int StMinMicros,            // 0-127000, or 0xF1-0xF9
    int MaxWaitFrames,          // WFTmax
    bool UseExtendedAddressing  // 29-bit vs 11-bit
);

enum AddressingMode { Normal, Extended, Mixed }
```

### UDS Service
```csharp
interface IUdsService {
    Task<ServiceResponse> ExecuteAsync(ServiceRequest request, ITransport transport, CancellationToken ct);
    byte ServiceId { get; }
    bool SupportsSubfunction { get; }
}

// Example: ReadDataByIdentifier
record ReadDidRequest(IReadOnlyList<ushort> Dids);
record ReadDidResponse(IReadOnlyList<DidValue> Values);
record DidValue(ushort Did, byte[] Data);
```

### OBD-II PID
```csharp
record ObdPidDefinition(
    byte Pid,
    string Name,
    Func<byte[], double> DecodeFormula,  // payload → physical value
    string Unit,
    double Min,
    double Max,
    string Description
);

// Usage:
var pid = ObdPidDatabase.Get(0x0C); // RPM
double rpm = pid.DecodeFormula(payload); // (A*256 + B) / 4
```

## Common Implementation Mistakes
| Mistake | Impact | Fix |
|---------|--------|-----|
| Line-by-line Python→C# translation | Non-idiomatic, hard to maintain | Port architecture/state machine; write C# native |
| Mixing transport framing in service | Cannot swap transport | Service only sees complete payload; transport handles framing |
| Forgetting copyright headers | License violation | Add `// Original: ...` header to every ported file |
| Not updating THIRD-PARTY-NOTICES.md | License violation | Document each ported library with version, license, URL |
| Porting GPL code by accident | Legal risk | Verify license at specific commit before porting |
| Duplicating ISO-TP in D-PDU + J2534 | Inconsistent behavior | Single ISO-TP impl; adapters call `ITransport.SendAsync/ReceiveAsync` |

## Testing Requirements
- **Wire vectors** from reference libs (not implementation) for each service/PID
- **ISO-TP state machine**: FF, CF, FC.Wait, FC.Ovflw, BS=0, STmin variations
- **Transport double**: In-memory pipe with configurable latency/error injection
- **Regression**: Test vectors stored in `tests/TestVectors/` (JSON format)
- **License audit**: Verify `THIRD-PARTY-NOTICES.md` complete before merge

## References
- `docs/research/OPEN-SOURCE-LIBRARIES.md` — Library evaluation, key files, portability
- `docs/research/LICENSE-COMPATIBILITY.md` — License matrix, compliance requirements
- `docs/research/PROTOCOL-RESEARCH.md` — Protocol specs, parameters, NRC table
- `docs/research/DIAGNOSTICS-HANDOFF.md` — Test vector format, integration points
- `src/AudiAI.Communication/Transport/` — Target location for ISO-TP
- `src/AudiAI.Communication/Uds/` — Target location for UDS services
- `src/AudiAI.Core/ObdII/` — Target location for PID database

## Limitations
- **SecurityAccess (0x27) seed/key** — ECU-specific algorithms; not portable
- **KWP2000/TP2.0** — No MIT reference lib; clean-room from ACTIA/ODIS
- **DoIP** — No MIT reference lib; implement from ISO 13400 spec
- **CAN FD** — Not in current scope; python-can-isotp supports but not ported