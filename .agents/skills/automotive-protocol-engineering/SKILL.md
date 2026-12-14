---
name: automotive-protocol-engineering
description: Implementera och validera fordonsdiagnostikprotokoll: ISO-TP, UDS, KWP2000/TP2.0, OBD-II, DoIP. Bygg på verifierade referenser och återanvändbara MIT-bibliotek.
activation:
  - Implementing new diagnostic protocol services (UDS 0x22, 0x19, KWP2000 0x1A, OBD-II Modes)
  - Adding transport framing (ISO-TP segmentation/reassembly, TP2.0, DoIP)
  - Porting/adapting python-udsoncan, python-can-isotp, python-OBD (MIT licensed)
  - Designing protocol state machines and error handling
---

# automotive-protocol-engineering (New R3)

## Activation Criteria
- Building or modifying protocol implementations in `AudiAI.Communication`
- Porting MIT-licensed reference implementations to C#/.NET 10
- Designing transport/service layer separation
- Implementing NRC handling, retry logic, session management

## Source-Backed Technical Knowledge (Verified 2026-12-13)

### Reusable MIT-Licensed Libraries (Ready to Port)

| Library | License | Key Components to Port | Status |
|---------|---------|------------------------|--------|
| **python-udsoncan** | MIT ✅ | `services/ReadDataByIdentifier`, `services/ReadDTCByStatusMask`, `services/SecurityAccess`, `client.py`, `server.py`, `nrc.py` | 🔄 Not started |
| **python-can-isotp** | MIT ✅ | `params.py` (BS, STmin, WFTmax), `socket.py` (state machine), `addressing.py` (normal/extended/mixed) | 🔄 Not started |
| **python-OBD** | MIT ✅ | `sensors.py` (PID database + formulas), `OBDCommand.py`, `OBDResponse.py`, `protocols.py` | 🔄 Not started |

> **License Compliance**: All three are MIT — can be freely adapted with copyright notice preserved. See `docs/research/LICENSE-COMPATIBILITY.md`.

### Protocol Stack Separation (Mandatory)

```
Application Layer
    ├── OBD-II (SAE J1979) → Modes 01, 02, 03, 07, 09
    ├── UDS (ISO 14229)    → 0x22, 0x19/0x02, 0x10, 0x27, 0x28
    └── KWP2000 (ISO 14230) → 0x10, 0x1A, 0x21, 0x22, 0x30
            │
Transport Layer
    ├── ISO-TP (ISO 15765-2) → Segmentation, Flow Control, Addressing modes
    ├── TP2.0 (VW)           → MSP_VW2000LP_on_TP20 over ISO-TP
    └── DoIP (ISO 13400)     → Vehicle ID, Routing Activation, Diagnostic
            │
Adapter Abstraction
    ├── D-PDU (ISO 22900-2)  → VAS 6154/6154A
    ├── J2534 (SAE J2534)    → MongoosePro, generic
    └── Simulator            → In-memory
```

### Verified Protocol Parameters (from MDF_VW.xml)

#### ISO-TP (Protocol `ISO_15765_3_on_ISO_15765_2`)
| Parameter | Default | MDF Ref |
|-----------|---------|---------|
| Phys Request CAN ID | 0x7E0 | `ID_CP_CanPhysReqId` |
| Response USDT CAN ID | 0x7E8 | `ID_CP_CanRespUSDTId` |
| Request Format | 5 (segmented 11-bit) | `ID_CP_CanPhysReqFormat` |
| Response Format | 5 | `ID_CP_CanRespUSDTFormat` |
| Block Size | 0 (unlimited) | `ID_CP_BlockSize` |
| STmin | 0 µs | `ID_CP_StMin` |
| Max Wait Frames | 255 | `ID_CP_CanMaxNumWaitFrames` |
| P2 Max | 150 ms | `ID_CP_P2Max` |
| P2* | 5.05 s | `ID_CP_P2Star` |

#### TP2.0 (Resource `ID_VAS6154_TP20_CAN1_HS_OBD6_14` = 805502981)
| Property | Value |
|----------|-------|
| Protocol | `MSP_VW2000LP_on_TP20` |
| Bus | CAN1 HS pins 6/14 |
| Request Prefix | `1A 9B` (per ACTIA IME) |
| Response Prefix | `5A 9B` (per ACTIA IME) |
| Init Sequence | Per ODIS engine.log 2026-12-13 |

### UDS Services — Implementation Priority
| Service | SID | Subfunction | Status | Python-udsoncan Reference |
|---------|-----|-------------|--------|---------------------------|
| ReadDataByIdentifier | 0x22 | — | ✅ Simulator | `services/ReadDataByIdentifier.py` |
| ReadDTCByStatusMask | 0x19 | 0x02 | ✅ Simulator | `services/ReadDTCByStatusMask.py` |
| DiagnosticSessionControl | 0x10 | 0x01/0x03 | 🔄 Needed | `services/DiagnosticSessionControl.py` |
| SecurityAccess | 0x27 | Seed/Key | 🔄 Needed | `services/SecurityAccess.py` |
| CommunicationControl | 0x28 | — | 🔄 Needed | `services/CommunicationControl.py` |

### KWP2000/TP2.0 Services — Implementation Priority
| Service | SID | Description | Status |
|---------|-----|-------------|--------|
| StartDiagnosticSession | 0x10 | Session control | 🔄 Needed |
| ReadMeasuringValues | 0x1A | Block read (VAG-specific) | 🔄 Needed |
| ReadDataByLocalIdentifier | 0x21 | Local DID | 🔄 Needed |
| ReadDataByCommonIdentifier | 0x22 | Standard DID | 🔄 Needed |
| InputOutputControl | 0x30 | IO control (blocked by policy) | ❌ Blocked |

## Recommended Implementation Workflows

### 1. Port python-udsoncan UDS Services
```csharp
// Target: AudiAI.Communication.Uds.Services
// Steps:
// 1. Copy service class structure (Request/Response/Parameter validation)
// 2. Adapt NRC handling → use `NegativeResponseException` with NRC enum
// 3. Integrate with existing `UdsProtocol` for request/response framing
// 4. Add to `UdsService` registry with SID mapping
// 5. Wire vector tests from standard + negative cases
```

### 2. Port python-can-isotp ISO-TP Stack
```csharp
// Target: AudiAI.Communication.Transport.IsoTp
// Steps:
// 1. Port `IsotpParams` (BS, STmin, WFTmax, addressing mode)
// 2. Port state machine: Idle → SendingFF → SendingCF / WaitingFC / Receiving
// 3. Implement `SendAsync` / `ReceiveAsync` with `CancellationToken`
// 4. Support normal (11-bit), extended (29-bit), mixed addressing
// 5. Test vectors: FF+CF, FC.WAIT, FC.OVFLW, BS=0, STmin variations
```

### 3. Port python-OBD PID Database
```csharp
// Target: AudiAI.Core.ObdII.ObdPidDatabase
// Steps:
// 1. Extract PID definitions from `obd/sensors.py` (name, formula, unit, min/max)
// 2. Convert to C# records: `ObdPidDefinition(Pid, Name, Formula, Unit, Range)`
// 3. Implement `Decode(byte[] payload) → PhysicalValue` per formula
// 3. Mode 01/02/09 command/response parsing
// 4. Test vectors: Known PID responses from standard
```

## Relevant API Contracts

### Transport Layer (Target)
```csharp
interface ITransport {
    Task<byte[]> SendAsync(byte[] payload, CancellationToken ct);
    Task<byte[]> ReceiveAsync(TimeSpan timeout, CancellationToken ct);
    void Configure(TransportConfig config);
}

record IsoTpConfig(
    int TxCanId,
    int RxCanId,
    AddressingMode Mode,      // Normal, Extended, Mixed
    int BlockSize,            // 0 = unlimited
    int StMinMicros,          // 0-127000, or 0xF1-0xF9 for 100-900µs
    int MaxWaitFrames         // WFTmax
);
```

### Service Layer (Target)
```csharp
interface IDiagnosticService {
    Task<ServiceResponse> ExecuteAsync(ServiceRequest request, ITransport transport, CancellationToken ct);
}

// UDS 0x22 Example:
record ReadDataByIdentifierRequest(IReadOnlyList<ushort> Dids);
record ReadDataByIdentifierResponse(IReadOnlyList<DidValue> Values);
```

## Common Implementation Mistakes
| Mistake | Impact | Fix |
|---------|--------|-----|
| Mixing transport framing with service logic | Cannot swap transport | Strict layer separation: transport returns complete payload |
| Hardcoding CAN IDs (0x7E0/0x7E8) | Only engine ECU works | Use `EcuDefinition.PhysicalRequestId/ResponseId` from profile |
| Not handling NRC 0x78 (ResponsePending) | Premature timeout | Retry with P2* timing; configurable max retries |
| Ignoring ISO-TP Flow Control | Multi-frame fails | Implement FC parsing: BS, STmin, WFTmax |
| Duplicating framing in D-PDU + J2534 | Inconsistent behavior | Single ISO-TP implementation; adapters only handle link |

## Testing Requirements
- **Wire vectors** for each service: positive, negative (NRC), pending (0x78), invalid
- **ISO-TP state machine tests**: FF, CF, FC.Wait, FC.Ovflw, BS=0, STmin variations
- **Transport double**: In-memory pipe simulating latency, errors, frame loss
- **Regression**: Test vectors from ISO/SAE standards (not implementation)

## References
- `docs/research/OPEN-SOURCE-LIBRARIES.md` — Library evaluation, key files
- `docs/research/LICENSE-COMPATIBILITY.md` — MIT porting guidelines
- `docs/research/PROTOCOL-RESEARCH.md` — Protocol specs, parameters, NRC table
- `docs/knowledge-base/uds-reference.md` — UDS services, DIDs, NRCs
- `docs/knowledge-base/kwp2000-reference.md` — KWP2000/TP2.0 services, init sequence
- `docs/knowledge-base/obd2-protocols.md` — OBD-II Modes, PID decoding
- `src/AudiAI.Communication/Uds/` — Current UDS implementation
- `src/AudiAI.Communication/ObdII/` — Current OBD-II implementation
- `src/AudiAI.Communication/J2534/IsoTpFraming.cs` — Current ISO-TP framing

## Limitations
- **No KWP1281/TP1.6** — Not in current scope; separate investigation needed
- **No DoIP end-to-end** — MDF has profile, implementation incomplete
- **SecurityAccess (0x27)** — Requires seed/key algorithm per ECU; not portable
- **TP2.0 init sequence** — Per ECU variant; must derive from ODIS log + ACTIA reference