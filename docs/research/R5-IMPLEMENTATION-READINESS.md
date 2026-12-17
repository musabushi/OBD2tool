# Phase R5: Implementation Readiness Assessment

**Date**: 2026-12-13
**Baseline Commit**: `784104b` (feat(research): establish automotive knowledge base)
**Assessment**: Compare research findings against committed DiagCore AI baseline

---

## Classification Framework

| Category | Definition |
|----------|------------|
| **Already Implemented** | Functionality exists in baseline code, tested |
| **Partially Implemented** | Skeleton exists, missing key features or has bugs |
| **Missing** | No implementation, requires new development |
| **Requires Hardware Validation** | Code exists but needs physical vehicle/adapter test |
| **Not Applicable** | Out of scope for current phase |
| **Requires Architectural Decision** | Needs design choice before implementation |

---

## Assessment by Research Area

### 1. VAS 6154A Communication (D-PDU)

| Feature | Status | Baseline Evidence | Gap |
|---------|--------|-------------------|-----|
| D-PDU DLL loading | ✅ Implemented | `PduApi.cs`, `Vas6154PduSession.cs` | — |
| CLL with zeroed flags | ✅ Implemented | Fixed in `a9fba88` | — |
| URID table (single pair) | ✅ Implemented | `Vas6154PduSession.cs` | Only 0x7E0/0x7E8 |
| **URID table per ECU** | ❌ Missing | Single hardcoded pair | Need profile-driven URID table |
| **Async wrapper with cancellation** | ❌ Missing | Sync `PDUStartComPrimitive` | Need `Task.Run` + `PDUCancelComPrimitive` |
| TP2.0 resource selection | 🔄 Partial | `VwTp20Identification.cs` probe | No service implementation |
| TP2.0 application payload | Unqualified | Candidate read | Verify ECU-specific service. [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |
| CoP+URID correlation | 🔄 Partial | Basic in `Vas6154PduSession.cs` | Need per-request tracking |
| DoIP path | 🔄 Partial | MDF profile exists, TCP stub | Incomplete |

**Priority Blockers**: URID table per ECU, async cancellation wrapper, TP2.0 service implementation

---

### 2. J2534 Communication (MongoosePro JLR)

| Feature | Status | Baseline Evidence | Gap |
|---------|--------|-------------------|-----|
| DLL loading (x86 host) | ✅ Implemented | `AudiAI.J2534Host`, `J2534NativeApi.cs` | — |
| Channel open/close | ✅ Implemented | `J2534DiagnosticSession.cs` | — |
| ISO-TP framing | ✅ Implemented | `IsoTpFraming.cs` tested with doubles | — |
| **Address pairing (`request + 8`)** | ❌ Bug | Hardcoded in `J2534DiagnosticSession.cs` | Use profile `PhysicalRequestId/ResponseId` |
| Flow control filter | 🔄 Partial | Installed but not cached | Error handling closes channel |
| `ERR_DEVICE_NOT_CONNECTED` | ❓ Unverified | Historical logs show error | Hardware validation needed |
| x86 host IPC | ✅ Implemented | `AudiAI.J2534Host` process | — |

**Priority Blockers**: Fix `request + 8` hardcoding, per-ECU filter management, hardware validation

---

### 3. Vehicle Identification

| Feature | Status | Baseline Evidence | Gap |
|---------|--------|-------------------|-----|
| VIN read (Mode 09 PID 0x02) | ✅ Implemented | `ObdIIProtocol.cs`, `LiveDataService.cs` | Simulator only |
| VIN read (UDS 0xF190) | ✅ Implemented | `UdsService.cs` | Simulator only |
| VIN decode (WMI/VDS/VIS) | ❌ Missing | No decoder | Need WMI→manufacturer, VDS→chassis map |
| ECU part number read (0xF191) | ✅ Implemented | `UdsService.cs` | Simulator only |
| VCDS label lookup | ✅ Implemented | `VagLabelLibrary.cs`, `VagLabelFileParser.cs` | Works with local VCDS |
| Dynamic profile loader | ❌ Missing | Static `AudiA3_8P_Bgu.cs` only | Need assembly scan + versioning |
| Fallback UI | ❌ Missing | No manual selection | Need Platform→Model→Engine picker |

**Priority Blockers**: VIN decoder, dynamic profile loader, fallback UI

---

### 4. ECU Discovery & Topology

| Feature | Status | Baseline Evidence | Gap |
|---------|--------|-------------------|-----|
| Static ECU catalog | ✅ Implemented | `UdsCatalogue.cs` (PQ35 only) | Hardcoded, single address pair |
| Auto Scan | 🔄 Partial | `AutoScanService.cs`, `AutoScanViewModel.cs` | Simulator only; writes outside temp |
| **Profile-driven ECU catalog** | ❌ Missing | Static `UdsCatalogue.cs` | Need `VehicleProfile.Ecus` list |
| Per-ECU physical addresses | ❌ Missing | `request + 8` bug in J2534; single URID in D-PDU | Need `EcuDefinition.PhysicalRequestId/ResponseId` |
| Gateway routing discovery | ❌ Missing | Not implemented | Read UDS 0x22 on 0x7F0 |
| Multi-ECU Auto Scan algorithm | ❌ Missing | Simulator only | Iterate catalog, configure link per ECU |
| Link restore after scan | ❌ Missing | Not implemented | Restore default 0x7E0/0x7E8 |

**Priority Blockers**: Profile-driven catalog, per-ECU addresses, Auto Scan isolation

---

### 5. OBD-II / UDS Services

| Feature | Status | Baseline Evidence | Gap |
|---------|--------|-------------------|-----|
| OBD-II Mode 01/02/03/07/09 | ✅ Implemented | `ObdIIProtocol.cs`, services | Simulator verified |
| PID decoding | ✅ Implemented | `ObdPidDecode.cs` | Partial PID set |
| UDS 0x22 (ReadDID) | ✅ Implemented | `UdsService.cs` | Simulator verified |
| UDS 0x19/0x02 (ReadDTC) | ✅ Implemented | `UdsService.cs` | Simulator verified |
| **NRC 0x78 (ResponsePending) handling** | ❌ Missing | Not implemented | Need retry with P2* timing |
| **SecurityAccess (0x27)** | ❌ Missing | Not implemented | ECU-specific seed/key |
| **DiagnosticSessionControl (0x10)** | ❌ Missing | Not implemented | Required for TP2.0/KWP2000 |
| KWP2000 0x1A/0x21/0x22 | ❌ Missing | Probe only (`VwTp20Identification`) | Full service implementation |

**Priority Blockers**: NRC 0x78 retry, 0x10 session control, KWP2000 services

---

### 6. Transport Layer (ISO-TP)

| Feature | Status | Baseline Evidence | Gap |
|---------|--------|-------------------|-----|
| J2534 ISO-TP (driver-managed) | ✅ Implemented | `IsoTpFraming.cs` | Tested with doubles |
| D-PDU ISO-TP (driver-managed) | ✅ Implemented | D-PDU handles it | — |
| **Standalone ISO-TP stack** | ❌ Missing | No portable implementation | Needed for simulator, DoIP, raw CAN |
| TP2.0 CAN transport | Probe only | Vendor-managed resource in current probe | Distinct from ISO-TP. [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |
| KWP1281 on K-Line | Unqualified | No implementation evidenced | Use the separate acknowledgement and transport evidence. [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |

**Open work** — Qualify the TP2.0 route and KWP application service. Assess application-managed ISO-TP only for a raw-CAN path.

---

### 7. VAG Measuring Values / VCDS Integration

| Feature | Status | Baseline Evidence | Gap |
|---------|--------|-------------------|-----|
| VCDS .lbl parser | ✅ Implemented | `VagLabelFileParser.cs`, `VagLabelLibrary.cs` | Reads 1189 files |
| Redirect resolution | ✅ Implemented | `VagLabelRedirect.cs` | Exact index > prefix |
| Encrypted .clb handling | ✅ Implemented | Shows "krypterad" | — |
| Measuring block display | ✅ Implemented | `VagCatalogViewModel` | Metadata only (no scaling) |
| **Measuring block scaling** | ❌ Not applicable | .lbl has no formulas | Verify on vehicle |
| **Part number → measuring blocks** | ✅ Implemented | `VagLabelLibrary.Lookup()` | Works with local VCDS |

**Status**: Well implemented for metadata; scaling requires vehicle verification

---

### 8. Test Infrastructure

| Feature | Status | Baseline Evidence | Gap |
|---------|--------|-------------------|-----|
| xUnit test suite | ✅ Implemented | 452 tests pass | — |
| Test doubles (simulator) | ✅ Implemented | `SimulatedEcu*`, `FakePduApi`, `NativePassThruApi` | — |
| **Test vectors (JSON format)** | ❌ Missing | Ad-hoc in test code | Need `tests/TestVectors/` from MIT libs |
| **MIT test vector adaptation** | ❌ Missing | Not done | python-udsoncan/isotp/OBD vectors |
| Auto Scan test isolation | ❌ Bug | Writes outside temp dir | Fix output path |
| Hardware test gates (T0-T8) | 📋 Planned | `development-roadmap.md` | Requires authorization |

**Priority Blockers**: Test vector extraction from MIT libs, Auto Scan isolation fix

---

## Prioritized Development Blockers (Ranked)

| Rank | Blocker | Area | Required For | Effort |
|------|---------|------|--------------|--------|
| 1 | **Fix `request + 8` hardcoding** | J2534 | Multi-ECU support | Low |
| 2 | **Per-ECU URID table (D-PDU)** | D-PDU | Multi-ECU support | Medium |
| 3 | **Async D-PDU wrapper** | D-PDU | Cancellation, T1 gate | High |
| 4 | **Portable ISO-TP stack** | Transport | Qualified raw CAN only | High (port python-can-isotp) |
| 5 | **Port python-udsoncan UDS services** | UDS | 0x10, 0x1A, 0x27, NRC 0x78 | High (port python-udsoncan) |
| 6 | **Port python-can-isotp ISO-TP** | Transport | Portable stack | High (port python-can-isotp) |
| 7 | **Extend existing OBD-II PID decoder** | OBD-II | Complete PID coverage | Medium |
| 8 | **Profile-driven ECU catalog** | Topology | Multi-ECU Auto Scan | Medium |
| 9 | **Dynamic profile loader** | Vehicle ID | Platform expansion | Medium |
| 9 | **VIN decoder** | Vehicle ID | Profile selection | Low |
| 10 | **TP2.0 service implementation** | D-PDU | PQ35 baseline (BGU) | High |
| 11 | **NRC 0x78 retry logic** | UDS | Robust communication | Medium |
| 12 | **Auto Scan test isolation** | Testing | CI reliability | Low |

---

## Architectural Decisions Required

| Decision | Options | Recommendation |
|----------|---------|----------------|
| **ISO-TP implementation** | Port python-can-isotp vs write from scratch vs use unverified C# lib | **Port python-can-isotp (MIT)** — proven, tested, MIT |
| **UDS services** | Port python-udsoncan vs extend current | **Port python-udsoncan (MIT)** — comprehensive, tested |
| **PID coverage** | Extend existing decoder | Use standards-backed definitions and independent vectors. [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |
| **Profile storage** | Embedded JSON vs external packages vs database | **External packages + embedded fallback** — versioning, extensibility |
| **TP2.0 and ISO-TP** | Separate CAN transports | Keep resource and application payload qualification explicit. [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |
| **Test vector format** | Custom JSON vs existing format | **Custom JSON** (see DIAGNOSTICS-HANDOFF.md) — cross-language |
| **C# library dependencies** | Use unverified .NET libs vs port Python | **Port Python MIT libs** — verified, active |

---

## Hardware Validation Dependencies

| Gate | Required Hardware | Blocked Features |
|------|-------------------|------------------|
| **T1** | VAS 6154A + authorized vehicle | D-PDU async, URID table and separate TP2.0 application service qualification |
| **T2** | MongoosePro JLR + authorized vehicle | J2534 address fix, filter management, x86 host stability |
| **T3** | Multiple vehicles (PQ35, MQB) | Profile-driven catalog, gateway topology |
| **T4** | Vehicle per service vertical | NRC 0x78, KWP2000, TP2.0 services |

---

## Recommended Next Steps (Immediate)

1. **Week 1**: Create `THIRD-PARTY-NOTICES.md`, begin porting python-can-isotp → `AudiAI.Communication.Transport.IsoTp`
2. **Week 2**: Port python-udsoncan UDS services (0x22, 0x19, 0x10, 0x27, 0x28) → `AudiAI.Communication.Uds.Services`
3. **Week 3**: Extend the existing decoder with standards-backed definitions
4. **Week 4**: Fix `request + 8` bug in J2534; implement per-ECU URID table in D-PDU
5. **Week 5**: Implement async D-PDU wrapper with `PDUCancelComPrimitive`
6. **Week 6**: Profile-driven ECU catalog loader; dynamic profile loader

---

## Readiness Summary

| Area | Readiness % | Primary Blocker |
|------|-------------|-----------------|
| D-PDU Communication | 60% | Async wrapper, per-ECU URID |
| J2534 Communication | 70% | `request + 8` fix, filter mgmt |
| Vehicle Identification | 40% | VIN decoder, dynamic profiles |
| ECU Discovery/Topology | 30% | Profile-driven catalog |
| OBD-II/UDS Services | 65% | NRC 0x78, 0x10, KWP2000 services |
| Transport Layer | 50% | Portable ISO-TP stack |
| VCDS Integration | 85% | Scaling formulas (vehicle verify) |
| Test Infrastructure | 60% | MIT test vectors, isolation fix |

**Overall**: Ready to begin implementation on prioritized blockers. No fundamental architectural gaps. Hardware validation (T1/T2) required for communication layer completion.