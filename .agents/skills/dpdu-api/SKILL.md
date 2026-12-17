---
name: dpdu-api
description: Granska eller ändra Volkswagen D-PDU API, PDUAPI_VW.dll, VAS 6154/6154A, MDF, native ABI eller sessionsfel över USB/RNDIS och DoIP.
activation:
  - Tasks involving VAS 6154/6154A communication via D-PDU API
  - When debugging CLL, URID table, CoP handling, or native interop issues
  - When implementing or reviewing D-PDU session management
---

# dpdu-api (Upgraded R3)

## Activation Criteria
- Working with VAS 6154/6154A via VW D-PDU API (PDUAPI_VW.dll)
- Implementing CLL creation, URID table management, or CoP correlation
- Debugging native interop: P/Invoke signatures, memory ownership, blocking calls
- Configuring MDF-defined resources and communication parameters

## Source-Backed Technical Knowledge (Verified 2026-12-13)

### Installed D-PDU APIs (Read-Only)
| Variant | Version | Path | DLL Verified |
|---------|---------|------|--------------|
| OE | 34.0.0 | `C:\Program Files\VW_PDUAPI_OE\` | ✅ 2,337,280 bytes, x64 |
| OS | 34.0.0 | `C:\Program Files\VW_PDUAPI_OS\` | ✅ 2,337,280 bytes, x64 |
| VCTool | 34.0.0 | `C:\Program Files\VCTool\VW_PDUAPI_VCTool\` | ⚠️ Not found at documented path |

> **Note**: OE and OS MDF_VW.xml are identical (333,948 bytes, created 2025-12-12).

### Verified Exports (PE Verified)
```
PDUGetVersion, PDUGetResourceIds, PDUCreateComLogicalLink,
PDUSetComParam, PDUGetUniqueRespIdTable, PDUSetUniqueRespIdTable,
PDUConnect, PDUDisconnect, PDUDestroyComLogicalLink,
PDUStartComPrimitive, PDUGetEventItem, PDUDestroyItem,
PDUGetLastError, PDUCancelComPrimitive
```

### MDF-Defined Resources (ModuleType 14 = VAS6154A) — Key Resources
| Resource EID | Resource ID | Short Name | Protocol | Bus/Pins |
|--------------|-------------|------------|----------|----------|
| `ID_VAS6154_UDS_CAN1_HS_OBD6_14` | 805502977 | VAS6154_UDS_CAN1_HS_OBD6_14 | ISO_15765_3_on_ISO_15765_2 | CAN1 HS pins 6/14 |
| `ID_VAS6154_KWP2000_CAN1_HS_OBD6_14` | 805502978 | VAS6154_KWP2000_CAN1_HS_OBD6_14 | ISO_14230_3_on_ISO_15765_2 | CAN1 HS pins 6/14 |
| `ID_VAS6154_TP20_CAN1_HS_OBD6_14` | **805502981** | VAS6154_TP20_CAN1_HS_OBD6_14 | **MSP_VW2000LP_on_TP20** | CAN1 HS pins 6/14 |
| `ID_VAS6154_TP16_CAN1_HS_OBD6_14` | 805502982 | VAS6154_TP16_CAN1_HS_OBD6_14 | MSP_VW2000LP_on_TP16 | CAN1 HS pins 6/14 |
| `ID_VAS6154_KW1281_TP16_CAN1_HS_OBD6_14` | 805502983 | VAS6154_KW1281_TP16_CAN1_HS_OBD6_14 | MSP_KW1281_on_TP16 | CAN1 HS pins 6/14 |
| `ID_ISO_13400_on_IEEE_802_3` | 805765121 | ISO_13400_on_IEEE_802_3 | ISO_14229_5_on_ISO_13400_2 | Ethernet (DoIP) |

### ISO-TP Communication Parameters (Protocol ID=2) — MDF Defaults
| Parameter | MDF COMPARAM_REF | Default Value | Notes |
|-----------|------------------|---------------|-------|
| Phys Request CAN ID | `ID_CP_CanPhysReqId` | 2016 (0x7E0) | Physical addressing |
| Response USDT CAN ID | `ID_CP_CanRespUSDTId` | 2024 (0x7E8) | Physical response |
| Phys Request Format | `ID_CP_CanPhysReqFormat` | 5 | Segmented 11-bit CAN |
| Response USDT Format | `ID_CP_CanRespUSDTFormat` | 5 | Segmented 11-bit CAN |
| Block Size (BS) | `ID_CP_BlockSize` | 0 | Unlimited |
| STmin | `ID_CP_StMin` | 0 µs | Minimum separation |
| Max Wait Frames | `ID_CP_CanMaxNumWaitFrames` | 255 | |
| P2 Max | `ID_CP_P2Max` | 150 ms | |
| P2* (Enhanced) | `ID_CP_P2Star` | 5.05 s | |

### CLL/URID/CoP Flow (Verified in Code)
1. **CLL**: `PDUCreateComLogicalLink` with resource ID, **4 zeroed flag bytes** (fix for `0x50` error)
2. **URID Table**: Set **offline** via `PDUSetUniqueRespIdTable` with app-owned table; activated on `PDUConnect`
3. **CoP**: `PDUStartComPrimitive` returns CoP handle; correlate via `PDUGetEventItem` → match CoP + URID + service ID
4. **Cleanup**: `PDUDisconnect` → `PDUDestroyComLogicalLink`; API objects freed via `PDUDestroyItem`

### Known Issues (Verified)
| Issue | Source | Status |
|-------|--------|--------|
| `0x50` at CLL if Create flags not zeroed | Historical log + code fix `a9fba88` | Fixed: 4 zeroed flag bytes |
| `0x63` at address param if `CP_CanPhysRespId` missing | MDF lacks `CP_CanPhysRespId` | Use `CP_CanRespUSDTId` (64) |
| Managed timeout cannot cancel blocking native call | `dpdu-api-reference.md` | Verify VW call duration, CoP terminal status and safe link retirement |
| URID table change online has different semantics | ISO 22900-2 §8.4.28 | Use offline set only |

## Recommended Implementation Workflows

### 1. Session Initialization (Correct Order)
```csharp
// 1. PDUGetVersion → verify module
// 2. Resolve the resource for the connected module, protocol, bus and pins.
//    Resource 805502981 is the VW OS 34.0.0 CAN1 TP2.0 MDF declaration.
// 3. PDUCreateComLogicalLink → with resource, pins, protocol, **zeroed flags**
// 4. Build URID table (app-owned) with physical request/response pairs per ECU
// 5. PDUSetUniqueRespIdTable → while link offline
// 6. PDUConnect → activates URID table
// 7. PDUStartComPrimitive per request → track CoP handle
```

### 2. Request/Response Correlation
```csharp
// Each request: track (CoP handle, URID, service ID, deadline)
// On PDUGetEventItem: verify event.CoP == request.CoP && event.URID == request.URID
// Positive response: service ID == request.ServiceID + 0x40
// NRC 0x78: await the final response for the outstanding request within its timing budget
// NRC != 0x78: terminal negative response
```

### 3. Cancellation and link reuse

The native cancel call operates on an assigned CoP. ISO 22900-2 specifies cancellation status and also permits success when the primitive has already finished. A managed token or `Task.Run` cannot interrupt an in-flight native call. Keep exclusive ownership of the link. Verify the same CoP reached `CANCELLED` or `FINISHED` for the VW reuse path. If native state is ambiguous, retire the link and reopen after cleanup. Keep the primary diagnostic result and cleanup status separately. [T1 lifecycle evidence](../../../docs/research/T1-PROTOCOL-VALIDATION.md#primitive-lifecycle-and-cancellation)

## Relevant API Contracts

### Current Implementation (To Wrap)
```csharp
// AudiAI.Communication.Pdu.PduApi — P/Invoke signatures
// AudiAI.Communication.Sessions.Vas6154PduSession — session management
// AudiAI.Communication.Pdu.VwTp20Identification — TP2.0 probe
```

### Target Contract (per adapter-architecture.md)
```csharp
interface IActiveLink {
    Task<LinkResult> ExchangeAsync(DiagnosticRequest request, Deadline deadline, CancellationToken ct);
    Task CloseAsync();
}

// D-PDU specific LinkSpec:
record PduLinkSpec(
    int ResourceId,           // e.g., 805502981 for TP2.0
    IReadOnlyDictionary<int, UridEntry> UridTable,  // ECU logical → (reqId, respId)
    Protocol Protocol         // ISO_15765_3_on_ISO_15765_2, MSP_VW2000LP_on_TP20, etc.
);

record UridEntry(int RequestId, int ResponseId, int UrId);
```

## Common Implementation Mistakes
| Mistake | Impact | Fix |
|---------|--------|-----|
| Passing non-zero Create flags to CLL | `0x50` error | Zero all 4 flag bytes |
| Setting URID table online | Different activation semantics | Set table while link offline |
| Using `CP_CanPhysRespId` (missing in MDF) | `0x63` error | Use `CP_CanRespUSDTId` (64) |
| Not freeing API event objects | Memory leak | Call `PDUDestroyItem` after copying event data |
| Assuming managed timeout cancels native call | Hang on blocking call | Measure native duration and verify terminal state before reuse |
| Single URID pair (0x7E0/0x7E8) for all ECUs | Only engine ECU works | Per-ECU URID entries from vehicle profile |

## Testing Requirements
- Unit: `PduApiInteropTests` — verify P/Invoke signatures, struct layout, calling convention
- Unit: `FakePduApi` — test double for CLL/URID/CoP flow without native DLL
- Integration: `Vas6154PduSessionTests` — URID table config, CoP correlation, error classification
- Regression: Test vectors for `0x50` fix, `0x63` handling, NRC 0x78 followed by final response, timeout classification
- Hardware: VAS 6154A USB test plan (`vas6154-hardware-test-plan.md`) — requires authorization

## References
- `docs/research/LOCAL-SOFTWARE-INVENTORY.md` — MDF resource table, communication parameters
- `docs/research/PROTOCOL-RESEARCH.md` — ISO-TP params, TP2.0 resource details
- `docs/knowledge-base/dpdu-api-reference.md` — CLL/URID/CoP flow, exports, ABI
- `docs/knowledge-base/vas6154-reference.md` — VAS 6154A paths, verification status
- `docs/knowledge-base/vas6154-hardware-test-plan.md` — Physical test procedure
- `src/AudiAI.Communication/Pdu/PduApi.cs` — P/Invoke definitions
- `src/AudiAI.Communication/Sessions/Vas6154PduSession.cs` — Session implementation

## Limitations
- **No VCTool D-PDU** at documented path — cannot verify differences
- **DoIP end-to-end unverified** — MDF has profile, TCP path incomplete in app
- **Resource IDs not portable** across D-PDU driver versions — must read from MDF at runtime
- **Blocking native calls** — an in-flight call can exceed the managed deadline
- **Single physical address pair per link** — URID table enables multiple ECUs but one link