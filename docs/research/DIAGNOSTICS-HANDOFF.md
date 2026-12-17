# Diagnostics Agent Handoff

Findings and requirements for the diagnostics/communication implementation agent.

---

## Protocol Implementation Priorities

### Phase 1 — Core Reading (Current Baseline)

| Protocol | Services | Status | Next |
|----------|----------|--------|------|
| **OBD-II** | Mode 01, 02, 03, 07, 09 | ✅ Simulator verified | Physical verification |
| **UDS** | 0x22 (ReadDID), 0x19/0x02 (ReadDTC) | ✅ Simulator verified | Physical verification, NRC 0x78 handling |
| **ISO-TP** | Segmentation, FC, addressing | ✅ J2534 path verified | D-PDU path URID regression fix |
| **TP2.0 (KWP2000)** | `1A 9B` ECU Identification | ✅ **Physically verified** (BSE/SIMOS71) | Extend to DTC/MWB/VIN with evidence |

### Phase 2 — PQ35 Platform Completion (A3 8P BSE — physically verified; BGU — catalog only)

| Protocol | Services | Status | Blockers | Solution |
|----------|----------|--------|----------|----------|
| **KWP2000/TP2.0** | ECU Identification (`1A 9B` → `5A 9B`) | ✅ **Physically verified** (BSE/SIMOS71, checkpoint `e0ed0b4`) | Other KWP2000 services need evidence | MDF resource `805502981` + runtime resolution implemented in `VwTp20Identification.cs` |
| **KWP2000/TP2.0** | Stored DTC Retrieval | **BLOCKED** | No authoritative service definition + reference response for BSE/SIMOS71 | Obtain ODIS/VCDS reference log for `18`/`58`? |
| **KWP2000/TP2.0** | Measuring Blocks (MWB) | **BLOCKED** | Vendor-specific MWB mapping + scaling per ECU variant | Obtain VCDS/ODIS reference log for MWB read on BSE/SIMOS71 |
| **KWP2000/TP2.0** | VIN Retrieval | **BLOCKED** | UDS `0x22 F190` not confirmed on KWP; KWP service unknown | Obtain reference log for VIN read on BSE/SIMOS71 |
| **KWP1281** | ECU-specific block titles | Unqualified | VW profiles on K-Line and TP1.6 CAN | [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |
| **Measuring Values** | Engine blocks 001-255, ABS, Climate, etc. | ❌ Missing | VCDS label parsing | Use `VagLabelLibrary` (already implemented) to load .lbl from `C:\Ross-Tech\VCDS\Labels\` |

### Phase 3 — Platform Expansion

| Platform | Protocols | ECUs | Priority |
|----------|-----------|------|----------|
| **MQB** | UDS/ISO-TP, DoIP | 30+ | High |
| **MLB** | UDS/ISO-TP, DoIP | 25+ | Medium |
| **MEB/PPE** | DoIP (primary) | Domain controllers | Medium |
| **PQ24/PQ34** | KWP1281/TP1.6 | Legacy | Low |

---

## Verified Technical Specifications (from MDF_VW.xml 2026-12-13)

### D-PDU ISO-TP Parameters (Protocol `ISO_15765_3_on_ISO_15765_2`)

| Parameter | Value | MDF COMPARAM_REF |
|-----------|-------|------------------|
| Phys Request CAN ID | 2016 (0x7E0) | `ID_CP_CanPhysReqId` default |
| Response USDT CAN ID | 2024 (0x7E8) | `ID_CP_CanRespUSDTId` default |
| Phys Request Format | 5 (segmented 11-bit) | `ID_CP_CanPhysReqFormat` default |
| Response USDT Format | 5 (segmented 11-bit) | `ID_CP_CanRespUSDTFormat` default |
| Block Size (BS) | 0 (unlimited) | `ID_CP_BlockSize` default |
| STmin | 0 µs | `ID_CP_StMin` default |
| Max Wait Frames | 255 | `ID_CP_CanMaxNumWaitFrames` default |
| P2 Max | 150 ms | `ID_CP_P2Max` default |
| P2* (Enhanced) | 5.05 s | `ID_CP_P2Star` default |

### VAS6154A TP2.0 resource — MDF Declaration + Physical Verification

| Property | Value | Verification Level |
|----------|-------|-------------------|
| Resource EID | `ID_VAS6154_TP20_CAN1_HS_OBD6_14` | Documented (MDF) |
| Resource ID | 805502981 | Documented (MDF) |
| Protocol | `MSP_VW2000LP_on_TP20` (protocol 100) | Documented (MDF) |
| Bus | CAN1 (ISO_11898_2_DWCAN) pins 6/14 | Documented (MDF) |
| Module Type | VAS6154A (ID=14) | Documented (MDF) |
| **Runtime Resource Resolution** | `HasResource()` in `VwTp20Identification.cs` | ✅ Implemented & Tested |
| **TP2.0 Channel Parameters** | DestAddr=1, TesterAddr=0, PhysIdFormat=0, PhysReqIdSetup=512, PhysRespIdSetup=513, PhysReqIdCon=1856, PhysRespIdCon=768 | ✅ Verified via MDF CPM_VWTP params |
| **KWP2000 Identification** | `1A 9B` → `5A 9B` + 48 bytes | ✅ **Physically verified** (BSE/SIMOS71, 2026-12-16) |
| **Sustained Session** | 60 seconds | ✅ **Physically verified** |
| **Controlled Reconnection** | Full teardown/rebuild | ✅ **Physically verified** |
| **Native Cleanup** | Complete handle release | ✅ **Physically verified** |

**Critical**: TP2.0 channel identifiers (DestAddr/TesterAddr) are **dynamically negotiated** per MDF CPM_VWTP parameters. They are NOT equivalent to ISO-TP CAN IDs 0x7E0/0x7E8.

### MongoosePro JLR J2534 Registration

| Property | Value |
|----------|-------|
| DLL | `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll` v1.1.16.0 x86 |
| Registry | `HKLM\SOFTWARE\WOW6432Node\OpenPort 2.0 J2534 Drivers` |
| FunctionLibrary | `monpj432.dll` (x86) |
| ConfigApplication | `MPConfigApp.exe` |
| Additional DLLs | `j2534_loader.dll`, `pthreadVC2.dll` |

---

## Adapter Integration Contracts

### Required: `IAdapterProvider` (from `adapter-architecture.md`)

```csharp
interface IAdapterProvider {
    Task<IReadOnlyList<AdapterDescriptor>> DiscoverAsync(CancellationToken ct);
    Task<AdapterDescriptor> DescribeAsync(string adapterId, CancellationToken ct);
}

interface IAdapterFactory {
    Task<IActiveLink> OpenAsync(AdapterSelection selection, LinkSpec spec, SessionPolicy policy, CancellationToken ct);
}

interface IActiveLink {
    Task<LinkResult> ExchangeAsync(DiagnosticRequest request, Deadline deadline, CancellationToken ct);
    Task CloseAsync();
}

interface ICapabilityResolver {
    CapabilityEvaluation Evaluate(DiagnosticOperation operation, SessionContext context);
}
```

### Current Implementations to Wrap

| Adapter | Current Class | Wrapper Needed | Key Config |
|---------|---------------|----------------|------------|
| **VAS 6154/6154A (D-PDU)** | `Vas6154PduSession` | `PduActiveLink` | ResourceID from MDF, URID table per ECU |
| **J2534 (MongoosePro, generic)** | `J2534DiagnosticSession` | `J2534ActiveLink` | FunctionLibrary=monpj432.dll, Protocol=ISO15765, Filter config |
| **Simulator** | `SimulatedEcu*` | `SimulatorActiveLink` | Scenario file, latency/error injection |
| **Direct USB/WinUSB** | Experimental | `UsbActiveLink` | Bulk endpoints, custom framing |
| **DoIP** | Stub in `Usb/` | `DoIPActiveLink` | TargetIP, RoutingActivationType, DoIP entity status |

### LinkSpec per Protocol

| Protocol | LinkSpec Fields |
|----------|-----------------|
| **ISO-TP (CAN)** | RequestCANId, ResponseCANId, AddressingMode (Normal/Extended), STmin, BS |
| **TP2.0** | Qualified CAN resource and ECU-specific application payload. [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |
| **TP1.6** | Qualified CAN resource and documented channel setup. |
| **KWP1281** | Confirm K-Line or the separate TP1.6 CAN profile. |
| **DoIP** | TargetIP, SourcePort, TargetPort, RoutingActivationType |



---

## Session & Correlation Model

### Unified OperationContext

```csharp
record OperationContext(
    Guid SessionId,
    string AdapterInstanceId,
    EcuTarget Target,           // Logical block + physical addresses
    Protocol Protocol,          // OBD-II, UDS, KWP2000, TP2.0, DoIP
    Transport Transport,        // D-PDU, J2534, USB, DoIP
    CorrelationTokens Tokens,   // CoP, URID, J2534 FilterID, DoIP RoutingID
    Deadline Deadline,
    CancellationToken Cancellation
);
```

### Correlation Requirements

| Transport | Correlation Tokens | Validation |
|-----------|-------------------|------------|
| **D-PDU** | CoP Handle, URID | Match CoP, URID in event, service ID +0x40 |
| **J2534** | Filter ID, Expected CAN ID | Verify filter match, complete payload (not START_OF_MESSAGE) |
| **DoIP** | Routing Activation ID, Source/Target Address | Match routing ID, UDS positive response |
| **Simulator** | Request ID | Match request/response ID |

### Error Classification (Must Distinguish)

| Classification | Description | User Visible |
|----------------|-------------|--------------|
| **Timeout** | No response within deadline | "No response from ECU" |
| **TransportError** | Adapter/DLL error (cable, driver) | "Adapter communication failed" |
| **NegativeResponse** | ECU returned 0x7F + NRC | "ECU refused: [NRC meaning]" |
| **ResponsePending** | NRC 0x78 received | "ECU busy, retrying..." |
| **InvalidResponse** | Wrong service ID, length, source | "Invalid response from ECU" |
| **ValidEmpty** | Positive response, no data | "No data available" |
| **Success** | Valid positive response with data | Data displayed |

---

## Safety Boundaries (Non-Negotiable)

From `diagnostic-safety.md` and `target-architecture.md`:

1. **Read-only by default** — No write services (0x2E, 0x3D, 0x27, 0x11, 0x10 0x03, etc.) without explicit user consent per operation
2. **Bridge validation** — All requests pass through `BridgeServer` policy check before native call
3. **Explicit session per adapter** — One adapter, one channel, one owner. No concurrent opens.
4. **Correlation mandatory** — Every response must match request context
5. **Sanitized logs** — No VIN, serial, raw traffic in Git or shared logs

### Bridge Policy (Current)

| Allowed | Blocked |
|---------|---------|
| OBD-II Mode 01, 02, 03, 07, 09 | OBD-II Mode 04, 05, 06, 08, 0A |
| UDS 0x22 (ReadDID) | UDS 0x2E (WriteDID), 0x3D (WriteMemory) |
| UDS 0x19/0x02 (ReadDTC) | UDS 0x14 (ClearDTC), 0x27 (SecurityAccess) |
| KWP2000 0x1A, 0x21, 0x22 | KWP2000 0x30 (IOControl), 0x3B (Write) |

---

## Test Vector Requirements

### Reusable MIT Test Vectors (Adapt from Upstream)

| Source | Protocol | Key Vectors to Adapt | License |
|--------|----------|---------------------|---------|
| **python-udsoncan tests** | UDS | All services 0x10-0x85, NRC handling, security access, session control | MIT ✅ |
| **python-can-isotp tests** | ISO-TP | FF, CF, FC.Wait, FC.Ovflw, BS=0, STmin variations, addressing modes | MIT ✅ |
| **Independent OBD-II vectors** | OBD-II | Mode 01/02/09, malformed payloads and correlation | Create from standards |

> **Action**: Adapt MIT test vectors to DiagCore JSON format (see Capture Format below). Store in `tests/TestVectors/`.

### Per Protocol/Adapter/ECU Matrix

| Vector Type | Description | Count Target |
|-------------|-------------|--------------|
| **Positive** | Valid request → valid response | 10+ per service |
| **Negative** | Valid request → 0x7F + NRC | 5+ per NRC |
| **ResponsePending** | 0x78 → retry → final | 3+ per service |
| **Timeout** | No response | 2+ per transport |
| **TransportError** | Cable unplugged, DLL error | 2+ per adapter |
| **InvalidResponse** | Wrong service ID, length, source | 3+ per protocol |
| **Partial/Multi-frame** | ISO-TP FF+CF, FC variations | 5+ per transport |

### Capture Format (Proposed)

```json
{
  "vectorId": "UDS-READ-DID-0xF190-POSITIVE-001",
  "protocol": "UDS",
  "transport": "ISO-TP",
  "adapter": "VAS6154A-D-PDU",
  "ecu": { "logical": "01", "physicalReq": "0x7E0", "physicalResp": "0x7E8" },
  "request": { "service": 0x22, "did": 0xF190, "payload": "22 F1 90" },
  "response": { "payload": "62 F1 90 57 41 55 5A 5A 5A 31 32 33 34 35 36 37 38 39", "timingMs": 45 },
  "correlation": { "cop": "0x1234", "urid": 1 },
  "expected": { "status": "Success", "vin": "WAUZZZ8P07A123456" }
}
```

---

## Immediate Implementation Tasks (Prioritized)

| # | Task | File(s) | Dependency | Source-Backed Detail | Status |
|---|------|---------|------------|----------------------|--------|
| 1 | **Per-ECU URID table switching** in D-PDU (ISO-TP) | `Vas6154PduSession.cs` | Profile address map | MDF declares separate resources per ECU/protocol; current code uses single URID for all | Verified |
| 2 | **Profile-driven address pairs** replace hardcoded 0x7E0/0x7E8 (ISO-TP) | `UdsCatalogue.cs` → Session config | Vehicle profile format | 47 unverified entries in UdsCatalogue; not connected to session | Verified |
| 3 | **Async D-PDU with cancellation** | `Vas6154PduSession.cs` | `PDUCancelComPrimitive` | "Managed timeout kan inte avbryta ett redan blockerande synkront native-anrop" | Verified |
| 4 | **Fix J2534 `request + 8`** → profile pairs (ISO-TP) | `J2534DiagnosticSession.cs`, `IsoTpFraming.cs` | Profile address map | Hardcoded assumption; PQ35 uses varied pairs per ECU | Verified |
| 5 | **Multi-ECU Auto Scan** with gateway routing | `AutoScanService.cs` | `UdsCatalogue` + Gateway | VCDS uses chassis `00` = full scan; ODIS reads routed ECUs from gateway | Verified |
| 6 | **Obtain KWP2000 service evidence** for BSE/SIMOS71 | Reference logs | ODIS/VCDS | DTC read (`18`/`58`?), MWB read, VIN read — all **BLOCKED** pending evidence | Verified |
| 7 | **Adapter contract implementation** | New `AudiAI.Communication/Adapters/` | Architecture decision | Wrap `Vas6154PduSession`, `VwTp20Identification`, `J2534DiagnosticSession` behind `IActiveLink` | Documented |
| 8 | **DoIP end-to-end verification** | DoIP stack | MDF profile exists | TCP path incomplete; vehicle ID, routing, diagnostic exchange unconfirmed | Unconfirmed |
| 9 | **Test vector framework** | `tests/TestVectors/` | MIT libraries | Adapt python-udsoncan/isotp vectors to DiagCore JSON format | Documented |

### ✅ COMPLETED: TP2.0 Physical Verification (Checkpoint `e0ed0b48130fb74f60dfbe3117a8b75b70dd55b4`, 2026-12-16)

**Vehicle**: Audi A3 8P 2007, 1.6 BSE (SIMOS71, part 06A906033EH, SW 9429)
**Achieved**:
- Runtime TP2.0 resource discovery (`VAS6154_TP20_CAN1_HS_OBD6_14`, protocol 100)
- Channel setup: STARTCOMM → link state 0x8052
- KWP2000 Identification: `1A 9B` → positive `5A 9B` + 48 bytes (byte-for-byte ODIS match)
- Sustained 60-second session, controlled reconnection, complete native cleanup
- One intermittent vendor-documented connect timeout, authorized recovery

**Distinctions from Historical ODIS Log**:
- Engine code: **BSE** (physically verified) ≠ BGU (catalog) ≠ Simos_EU_IV (ODIS label)
- ECU variant: **SIMOS71** (verified) — different from BGU's ECU
- TP2.0 channel IDs: **DestAddr=1, TesterAddr=0** (MDF CPM_VWTP) ≠ ISO-TP 0x7E0/0x7E8
- UDS on this ECU: **Confirmed absent** (Tester Present timeout)

**Conclusion**: TP2.0 transport with KWP2000 `1A 9B` identification is **implemented and physically verified**. Remaining KWP2000 services (DTC, MWB, VIN) remain **BLOCKED** per diagnostic-safety.md pending authoritative service definition + reference response.

---

## Reusable Open-Source Components (MIT License)

| Component | Source | What to Port/Adapt | Key Files |
|-----------|--------|-------------------|-----------|
| **UDS Services** | python-udsoncan (MIT) | ReadDataByIdentifier (0x22), ReadDTCByStatusMask (0x19/0x02), NRC handling, SecurityAccess (0x27) | `udsoncan/services/`, `client.py`, `server.py` |
| **ISO-TP Stack** | python-can-isotp (MIT) | Segmentation/reassembly, Flow Control (BS, STmin, WFTmax), Addressing modes | `isotp/params.py`, `socket.py`, `addressing.py` |
| **OBD-II PIDs** | Existing project decoder | Extend with standards-backed data | [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |

> **License**: All three are MIT — can be freely adapted with copyright notice preserved.

---

## References

- [Protocol Architecture](../../architecture/protocol-architecture.md)
- [Adapter Architecture](../../architecture/adapter-architecture.md)
- [Target Architecture](../../architecture/target-architecture.md)
- [Diagnostic Safety](../knowledge-base/diagnostic-safety.md)
- [ECU Addressing](../knowledge-base/ecu-addressing.md)
- [D-PDU API Reference](../knowledge-base/dpdu-api-reference.md)
- [J2534 Reference](../knowledge-base/j2534-reference.md)
- [UDS Reference](../knowledge-base/uds-reference.md)
- [KWP2000 Reference](../knowledge-base/kwp2000-reference.md)
- [KWP2000 BSE/SIMOS71 Research](../knowledge-base/kwp2000-bse-simos71-research.md) — **Physically verified services**
- [Hardware Validation](../knowledge-base/hardware-validation.md)
- [LOCAL-SOFTWARE-INVENTORY.md](LOCAL-SOFTWARE-INVENTORY.md)
- [PROTOCOL-RESEARCH.md](PROTOCOL-RESEARCH.md)
- [OPEN-SOURCE-LIBRARIES.md](OPEN-SOURCE-LIBRARIES.md)