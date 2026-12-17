# Implementation Opportunities

Comparison of research findings against existing DiagCore AI implementation. Identifies reusable code, gaps, mistakes, and architectural improvements.

---

## Reusable Functionality (Don't Rewrite)

### ✅ Already Well-Implemented

| Component | Location | Status | Notes |
|-----------|----------|--------|-------|
| **OBD-II Protocol (Modes 01/02/03/07/09)** | `AudiAI.Communication/ObdII/` | Verified | Clean PID decoding, services, readiness |
| **UDS Core (0x22, 0x19)** | `AudiAI.Communication/Uds/` | Verified | Good service abstraction, NRC handling |
| **ISO-TP Framing (J2534 path)** | `AudiAI.Communication/J2534/IsoTpFraming.cs` | Verified | Tested with test doubles |
| **D-PDU URID/CLL Management** | `AudiAI.Communication/Pdu/`, `Vas6154PduSession.cs` | Verified | URID table config, CoP correlation |
| **Bridge Server (Policy Enforcement)** | `AudiAI.Communication/Bridge/BridgeServer.cs` | Verified | Blocks write ops, validates payloads |
| **Vehicle Profile System** | `AudiAI.Vehicle/*.cs` | Verified | Extensible, versioned profiles |
| **SQLite/Storage** | `AudiAI.Storage/` | Verified | EF Core, migrations, entities |
| **Test Infrastructure** | `AudiAI.Tests/` | Verified | 452 passing, good doubles |

### 🔄 Partially Implemented (Extend, Don't Replace)

| Component | Location | Gap | Action |
|-----------|----------|-----|--------|
| **Auto Scan** | `AutoScanService.cs`, `AutoScanViewModel.cs` | Simulator only | Add physical path via adapter contract |
| **TP2.0/KWP2000** | `VwTp20Identification.cs` | Probe only | Full service implementation |
| **DoIP** | `Usb/` stub | TCP skeleton | Complete vehicle ID + routing |
| **ECU Catalog** | `UdsCatalogue.cs` | A3 8P only | Add platform-driven catalog loader |
| **Measuring Values** | `ObdSensorCatalogue.cs` | OBD PIDs only | Add VAG measuring blocks from VCDS |

---

## Implementation Mistakes / Risks

| Issue | Location | Severity | Evidence | Fix |
|-------|----------|----------|----------|-----|
| **Hardcoded `request + 8` offset** | `J2534DiagnosticSession.cs`, J2534 code | High | `ecu-addressing.md` documents this as wrong | Use profile-defined address pairs |
| **Single URID per logical link (ISO-TP)** | `Vas6154PduSession.cs` | Medium | Each CLL configured for one ECU; gap is per-ECU URID switching for multi-ECU sessions | URID table switching per ECU from profile |
| **No negative response correlation** | `UdsService.cs` | Medium | NRC 0x78 not distinguished from timeout | Track CoP/URID per request |
| **Simulator bypasses transport** | `SimulatedEcu*.cs` | Medium | Tests don't catch framing errors | Add transport-level test doubles |
| **Auto Scan writes outside temp** | `AutoScanViewModelTests.cs` | Low | `hardware-validation.md` notes this | Fix test isolation |
| **No session timeout on blocking native call** | `Vas6154PduSession.cs` | High | `dpdu-api-reference.md` documents this | Async wrapper with cancellation |

---

## Missing Protocol Capabilities

| Capability | Current | Needed | Priority | Evidence |
|------------|---------|--------|----------|----------|
| **KWP2000/TP2.0 ECU Identification (`1A 9B`)** | ✅ **Physically verified** (BSE/SIMOS71) | — | **Done** | Checkpoint `e0ed0b4`: `5A 9B` + 48 bytes, 60s sustained, reconnection, full cleanup |
| **KWP2000/TP2.0 DTC Retrieval** | **BLOCKED** | Service definition + reference response | High (PQ35) | No authoritative definition for BSE/SIMOS71 (`18`/`58`?) |
| **KWP2000/TP2.0 Measuring Blocks** | **BLOCKED** | MWB mapping + scaling per ECU | High (PQ35) | Vendor-specific; no VCDS/ODIS reference for BSE/SIMOS71 |
| **KWP2000/TP2.0 VIN Read** | **BLOCKED** | Service definition + reference response | High (PQ35) | UDS `0x22 F190` not confirmed on KWP; KWP service unknown |
| **KWP1281/TP1.6** | None | Init, block transfer | Medium (legacy) | MDF declares resources; VW OS has KW1281 on TP1.6 |
| **DoIP Vehicle ID + Routing** | TCP stub | Full handshake | Medium (VAS 6154A) | MDF profile exists; end-to-end unconfirmed |
| **CAN FD** | None | 2Mbps, 64-byte frames | Low (future) | MLB/MEB platforms |
| **UDS 0x2C (Dynamically Define DID)** | None | Live data optimization | Medium | MQB+ platforms |
| **UDS 0x2E/0x3D (Write/WriteMemory)** | Blocked by policy | For future T8 | Low | Policy: read-only |
| **Security Access (0x27)** | None | Seed/Key for protected | Low (T8) | SFD required |

**Note**: "BLOCKED" = implemented but gated pending authoritative service definition + reference response from verified tool (ODIS/VCDS) on the specific ECU variant (per diagnostic-safety.md).

### ✅ RESOLVED: PQ35 Engine ECU TP2.0 Transport (BSE/SIMOS71)

**Physical Verification (Checkpoint `e0ed0b48130fb74f60dfbe3117a8b75b70dd55b4`, 2026-12-16)**:
- **Vehicle**: Audi A3 8P 2007, 1.6 **BSE** (engine code, marketing/specification) — SIMOS71 (ECU family/variant label), part 06A906033EH, SW 9429
- **Transport**: TP2.0 (`MSP_VW2000LP_on_TP20`, resource `805502981`) — runtime discovered via MDF
- **Channel**: STARTCOMM → link state 0x8052; MDF CPM_VWTP configuration: DestAddr=1, TesterAddr=0, PhysReqIdCon=1856 (0x740), PhysRespIdCon=768 (0x300) — **MDF configuration parameters, not bus-captured CAN identifiers**
- **KWP2000 Identification**: `1A 9B` → `5A 9B` + 48 bytes (byte-for-byte ODIS match)
- **Session**: 60s sustained, controlled reconnection, complete native cleanup
- **Intermittent Connect Timeout**: ⚠️ One occurrence (vendor-documented, authorized recovery)

**Distinctions from Historical ODIS Log / BGU Catalog**:
- **Engine code**: **BSE** (physically verified, marketing/specification) ≠ **BGU** (catalog profile) ≠ **Simos_EU_IV** (ODIS log diagnostic variant label)
- **ECU variant label**: **SIMOS71** (verified) ≠ Simos_EU_IV (ODIS label for different engine code)
- **TP2.0 channel setup**: MDF CPM_VWTP configuration parameters (DestAddr=1, TesterAddr=0, PhysReqIdCon=1856/0x740, PhysRespIdCon=768/0x300) — **MDF configuration, not bus-verified CAN IDs** ≠ ISO-TP 0x7E0/0x7E8
- **UDS on this ECU**: **Confirmed absent** (Tester Present timeout on ISO-TP link)

**Implementation**: `VwTp20Identification.cs` + `ITp20PduApi` — runtime resource validation, TP2.0 channel setup, KWP2000 `1A 9B` identification.

**Remaining for PQ35 baseline**: KWP2000 DTC, MWB, VIN services — all **BLOCKED** pending evidence.

---

## Architectural Improvements

### 1. Adapter Abstraction (In Progress per `adapter-architecture.md`)

**Current**: Direct coupling to `Vas6154PduSession`, `J2534DiagnosticSession`

**Target**: `IAdapterProvider` → `IAdapterFactory` → `IActiveLink` → `ICapabilityResolver`

```csharp
// Proposed contract (from adapter-architecture.md)
interface IActiveLink {
    Task<LinkResult> ExchangeAsync(Request request, Deadline deadline, CancellationToken ct);
    Task CloseAsync();
}
```

**Benefit**: Swap VAS/J2534/Simulator without changing diagnostic logic.

### 2. Profile-Driven Address Resolution

**Current**: Hardcoded in `UdsCatalogue.cs`, `Vas6154PduSession.cs`

**Target**: `IVehicleProfile` provides `IReadOnlyList<EcuAddressMapping>` with:
- Logical block (VCDS number)
- Physical request/response CAN IDs
- Protocol (UDS/KWP2000/TP2.0)
- Gateway routing hints

### 3. Session/Operation Correlation

**Current**: Partial (CoP/URID in D-PDU, filter in J2534)

**Target**: Unified `OperationContext` with:
- Session ID
- Adapter instance ID
- Target ECU (logical + physical)
- Protocol + transport
- Correlation tokens (CoP, URID, J2534 filter ID)
- Deadline/cancellation chain

### 4. Test Vector Framework

**Current**: Ad-hoc test vectors in xUnit tests

**Target**: `TestVector` library with:
- Standardized capture format (JSON)
- Negative/positive/partial/timeout cases
- Per-protocol, per-ECU, per-adapter matrix
- CI integration for regression detection

---

## Development Time Reduction Opportunities

| Opportunity | Est. Savings | Approach |
|-------------|--------------|----------|
| **Port python-udsoncan UDS services** | 2-3 weeks | MIT license — adapt `ReadDataByIdentifier`, `ReadDTCByStatusMask`, NRC handling |
| **Port python-can-isotp ISO-TP** | 1-2 weeks | MIT license — adapt state machine for .NET |
| **Extend existing OBD-II PID coverage** | Scope by supported PID | Use standards-backed definitions and independently constructed vectors |
| **Adopt VCDS label parser** | 2 weeks | Clean-room from format analysis (R1-5) |
| **Generate ECU catalog from ODX** | 3-4 weeks | Requires licensed ODX — runtime import only |
| **Auto-generate DID/PID models** | 1 week | T4 templates or source generators from CSV/JSON |

---

## Recommended Libraries & Integration

| Need | Recommendation | License | Integration |
|------|----------------|---------|-------------|
| **ISO-TP Stack** | Port `python-can-isotp` | MIT | Core transport layer |
| **UDS Services** | Port `python-udsoncan` | MIT | `AudiAI.Communication/Uds/` |
| **OBD-II PIDs** | Extend existing decoder | [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) | `AudiAI.Core/ObdII/` |
| **CAN Interface (PC)** | `PCAN-Basic` / `Kvaser` | Proprietary | Hardware-specific adapters |
| **J2534** | Current `J2534NativeApi` | — | Keep, improve filter handling |
| **D-PDU** | Current `PduApi` | — | Keep, add async wrapper |
| **ODX Parsing** | Runtime-only, licensed | Proprietary | Optional import feature |

---

## Testing Strategy Improvements

| Area | Current | Recommended |
|------|---------|-------------|
| **Unit Tests** | Good coverage | Keep, add protocol-specific vectors |
| **Integration (Simulator)** | Good | Add transport-level fault injection |
| **Integration (Hardware)** | Manual only | CI with hardware-in-loop (separate, authorized) |
| **Regression Detection** | Manual | Automated test vector comparison |
| **Contract Tests** | None | Adapter contract compliance suite |

---

## Immediate Next Steps (Priority Order)

1. **Fix `request + 8` hardcoding** — Use profile address pairs (blocks J2534 multi-ECU)
2. **Add URID table per ECU (ISO-TP)** — Enable non-engine ECU reads on VAS
3. **Profile-driven catalog loader** — Replace static `UdsCatalogue.cs`
4. **Adapter contract implementation** — Decouple diagnostic logic from transport
5. **Obtain KWP2000 service evidence** — DTC read, MWB read, VIN read for BSE/SIMOS71 (ODIS/VCDS reference logs)
6. **Async D-PDU with cancellation** — Wrap native calls with `PDUCancelComPrimitive`
7. **Port python-udsoncan UDS services** — Replace custom services with proven implementation
8. **Port python-can-isotp ISO-TP** — Replace custom framing with proven implementation
9. **VCDS label parser** — Build measuring value catalog from 1,189 .lbl files

### ✅ COMPLETED (Checkpoint `e0ed0b4`)
- **TP2.0 transport + KWP2000 `1A 9B` identification** — Physically verified on BSE/SIMOS71

---

## Handoff to Diagnostics Agent

See [DIAGNOSTICS-HANDOFF.md](DIAGNOSTICS-HANDOFF.md) for:
- Protocol implementation priorities
- Adapter integration contracts
- Test vector requirements
- Safety boundary enforcement

## Handoff to Application Agent

See [APPLICATION-HANDOFF.md](APPLICATION-HANDOFF.md) for:
- Profile/vehicle selection UX
- Session state visualization
- Report/export requirements
- AI mechanic integration points