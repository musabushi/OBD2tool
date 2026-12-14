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

### Phase 2 — PQ35 Platform Completion (A3 8P BGU)

| Protocol | Services | Status | Blockers | Solution |
|----------|----------|--------|----------|----------|
| **KWP2000/TP2.0** | 0x10 (Session), 0x1A (ECU identification candidate), 0x21/0x22 (ReadData) | 🔄 Probe only | Init sequence per ECU, block transfer logic | Evaluate MDF resource `ID_VAS6154_TP20_CAN1_HS_OBD6_14` (805502981) for the documented ECU route. ACTIA's example application bytes need independent variant evidence. |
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

### VAS6154A TP2.0 resource candidate for the ODIS engine route

| Property | Value |
|----------|-------|
| Resource EID | `ID_VAS6154_TP20_CAN1_HS_OBD6_14` |
| Resource ID | 805502981 |
| Protocol | `MSP_VW2000LP_on_TP20` |
| Bus | CAN1 (ISO_11898_2_DWCAN) pins 6/14 |
| Module Type | VAS6154A (ID=14) |
| Request Prefix | `1A 9B` (per ACTIA IME reference) |
| Response Prefix | `5A 9B` (per ACTIA IME reference) |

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
| **TP2.0** | Runtime resource for the selected module, bus and pins, with a variant-qualified KWP service |
| **TP1.6** | CAN bus, profile-specific channel and CoP settings |
| **DoIP** | TargetIP, SourcePort, TargetPort, RoutingActivationType |
| **KWP1281** | K-Line init, Block counter, Checksum type |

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

### Per Protocol/Adapter/ECU Matrix

| Vector Type | Description | Count Target |
|-------------|-------------|--------------|
| **Positive** | Valid request → valid response | 10+ per service |
| **Negative** | Valid request → 0x7F + NRC | 5+ per NRC |
| **ResponsePending** | 0x78 → await final response on the outstanding request | 3+ per service |
| **Timeout** | No response | 2+ per transport |
| **TransportError** | Cable unplugged, DLL error | 2+ per adapter |
| **InvalidResponse** | Wrong service ID, short payload | 3+ per protocol |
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

| # | Task | File(s) | Dependency | Source-Backed Detail |
|---|------|---------|------------|----------------------|
| 1 | Fix `request + 8` → profile address pair | `J2534DiagnosticSession.cs`, `J2534NativeApi.cs` | Profile address map | ECU addressing doc: "Delar av J2534-koden använder fortfarande `request + 8`" — use profile-defined pairs |
| 2 | URID table per ECU in D-PDU | `Vas6154PduSession.cs` | Profile address map | MDF default 0x7E0/0x7E8; URID table set offline, activated on Connect |
| 3 | KWP2000 0x1A/0x22 implementation | New `Kwp2000Service.cs` | TP2.0 init sequence | MDF resource `ID_VAS6154_TP20_CAN1_HS_OBD6_14`; qualify the application service for the ECU variant |
| 4 | Qualify D-PDU cancellation and link reuse | `Vas6154PduSession.cs` | ISO 22900-2 and VW terminal-state evidence | A successful cancel can race with completion. A managed timeout cannot interrupt a blocking native call. |
| 5 | Adapter contract implementation | New `AudiAI.Communication/Adapters/` | Architecture decision | Wrap `Vas6154PduSession`, `J2534DiagnosticSession` behind `IActiveLink` |
| 6 | Profile-driven ECU catalog loader | Replace `UdsCatalogue.cs` | Vehicle profile format | AutoScan.txt has 338 chassis entries; VCDS .lbl has 1189 measuring block files |

---

## Reusable Open-Source Components (MIT License)

| Component | Source | What to Port/Adapt | Key Files |
|-----------|--------|-------------------|-----------|
| **UDS Services** | python-udsoncan (MIT) | ReadDataByIdentifier (0x22), ReadDTCByStatusMask (0x19/0x02), NRC handling for the read-only services | `udsoncan/services/`, `client.py`, `connections.py` |
| **ISO-TP Stack** | python-can-isotp (MIT) | Segmentation/reassembly, Flow Control (BS, STmin, WFTmax), Addressing modes | `isotp/protocol.py`, `isotp/address.py`, `isotp/tpsock/` |
| **OBD-II PIDs** | Applicable SAE/ISO definitions | Independent wire vectors. python-OBD is GPL-2.0-only. | Existing OBD models and decoders |

> For upstream UDS and ISO-TP references, verify the pinned MIT revision and preserve the applicable notices. The OBD PID work uses standard definitions and independent vectors.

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
- [Hardware Validation](../knowledge-base/hardware-validation.md)
- [LOCAL-SOFTWARE-INVENTORY.md](LOCAL-SOFTWARE-INVENTORY.md)
- [PROTOCOL-RESEARCH.md](PROTOCOL-RESEARCH.md)
- [OPEN-SOURCE-LIBRARIES.md](OPEN-SOURCE-LIBRARIES.md)