# R3 Implementation Handoff Packages

Prioritized implementation task packages derived from Phase R3 research. Each package includes evidence, acceptance criteria, dependencies, regression tests, and unresolved questions.

---

## Package 1: VAS 6154A Communication Recovery

**Priority**: CRITICAL — Unblocks physical hardware validation (T1 gate)

### Evidence
- MDF_VW.xml: Resource `ID_VAS6154_TP20_CAN1_HS_OBD6_14` = 805502981 for TP2.0
- MDF: ISO-TP params — PhysReq=0x7E0, RespUSDT=0x7E8, Format=5, BS=0, STmin=0, P2Max=150ms, P2*=5.05s
- Code: `Vas6154PduSession.cs` has sync `PDUStartComPrimitive` — cannot cancel
- Historical: `0x50` CLL error fixed by zeroing 4 flag bytes (`a9fba88`)
- Hardware test: CLL success, URID active, first ECU read timeout (Dec 13, 2026)

### Acceptance Criteria
1. **Async D-PDU wrapper** — `ExchangeAsync` with `CancellationToken`; cancel → `PDUCancelComPrimitive` + cleanup
2. **Per-ECU URID table** — Build from vehicle profile `EcuDefinition.PhysicalRequestId/ResponseId`; set offline, activate on Connect
3. **TP2.0 resource selection** — Verify applicability of declared resource `805502981` and qualify the exact KWP application service independently. [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20)
4. **Error classification** — Distinguish Timeout / TransportError / NegativeResponse / ResponsePending / InvalidResponse / ValidEmpty / Success
5. **CoP+URID correlation** — Verify event.CoP == request.CoP && event.URID == request.URID

### Dependencies
- `automotive-protocol-engineering` skill for KWP2000/TP2.0 service implementation
- `diagnostic-quality-assurance` for test vector design
- Vehicle profile with ECU address map (Package 3)

### Regression Tests
| Test | Vector | Expected |
|------|--------|----------|
| `CLL_ZeroFlags` | CLL with 4 zeroed flag bytes | Success (no 0x50) |
| `URID_MultiECU` | URID table with 5 entries | Each ECU addressable |
| `TP20_EngineRead` | Qualified resource and ECU-specific request | Correlated, documented ECU response |
| `Cancel_DuringBlockingCall` | Cancel token during `PDUStartComPrimitive` | Cleanup via `PDUCancelComPrimitive` |
| `NRC78_Retry` | 0x78 → retry → success | Retry count > 0, final success |

### Unresolved Questions
- [ ] Does `PDUCancelComPrimitive` reliably unblock `PDUStartComPrimitive` on all D-PDU versions?
- [ ] TP2.0 init sequence per ECU variant — derive from ODIS log + ACTIA reference
- [ ] Resource ID portability across D-PDU driver versions — read from MDF at runtime

---

## Package 2: J2534 Communication Reliability

**Priority**: HIGH — Unblocks MongoosePro JLR qualification (T2 gate)

### Evidence
- Registry: `HKLM\SOFTWARE\WOW6432Node\OpenPort 2.0 J2534 Drivers` → FunctionLibrary=`monpj432.dll`
- DLL: `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll` v1.1.16.0 x86
- Code: `J2534DiagnosticSession.cs` uses `request + 8` for response ID — **wrong**
- Code: Flow control filter installed but not cached; error closes channel
- Code: `IsoTpFraming.cs` tested with doubles; 11-bit normal addressing

### Acceptance Criteria
1. **Fix address pairing** — Use profile `EcuDefinition.PhysicalRequestId/ResponseId` instead of `request + 8`
2. **Per-ECU channel/filter** — Either `PassThruConnect` per ECU or dynamic filter management
3. **Flow control filter** — Always install `ISO15765_FLOW_CONTROL_FILTER`; verify complete payload (not `START_OF_MESSAGE`)
4. **Error handling** — `StopMsgFilter` in `finally`; classify `ERR_DEVICE_NOT_CONNECTED` as TransportError
5. **x86 host stability** — IPC health checks; graceful reconnect

### Dependencies
- `automotive-protocol-engineering` for ISO-TP stack (shared with D-PDU)
- `ecu-topology-discovery` for per-ECU address map
- `diagnostic-quality-assurance` for test vectors

### Regression Tests
| Test | Vector | Expected |
|------|--------|----------|
| `AddressPair_Profile` | Engine 0x7E0/0x7E8, ABS 0x7E2/0x7EA | Correct ECU addressed |
| `FlowControlFilter_Installed` | Multi-frame response | Complete payload returned |
| `FilterError_Cleanup` | Filter install fails | Channel closed, no leak |
| `ReadMsgs_CompletePayload` | ISO-TP FF+CF | Returns reassembled payload only |
| `MultiECU_Sequential` | Engine → Gateway → ABS | Each gets correct response |

### Unresolved Questions
- [ ] Physical hardware verification pending — `ERR_DEVICE_NOT_CONNECTED` in logs
- [ ] Single channel + dynamic filters vs multiple channels — performance vs complexity
- [ ] AlfaOBD J2534-Sharp (x64 MSIL) as alternative — evaluate compatibility

---

## Package 3: Universal Vehicle Identification

**Priority**: HIGH — Required for profile-driven everything

### Evidence
- AutoScan.txt: 338 chassis codes; `8P` = Audi A3 8P (PQ35), address `00`
- VIN decoding: WMI → manufacturer, VDS positions 4-6 → chassis (e.g., "8P0" → "8P")
- **Engine code NOT in VIN** — must read from ECU (UDS 0xF191/0xF193)
- VCDS label lookup: `VagLabelLibrary` implemented — part number → measuring blocks
- Profile selection: `AudiA3_8P_Bgu` static; need dynamic loader

### Acceptance Criteria
1. **VIN read pipeline** — Mode 09 PID 0x02 → UDS 0x22 0xF190 fallback
2. **VIN → chassis → platform** — Decode WMI/VDS; map to AutoScan.txt chassis code
3. **Engine code resolution** — Read ECU part number (UDS 0xF191) + system name (0xF193) → VCDS label lookup
4. **Profile loader** — Scan `AudiAI.Vehicle` assembly + external packages; versioned profiles
5. **Fallback UI** — Manual selection grouped by Platform → Model → Engine Code

### Dependencies
- `vehicle-identification` skill for identification logic
- `automotive-library-integration` for OBD-II Mode 09 / UDS 0xF190 (use the existing OBD-II decoder and standards-backed vectors)
- `ecu-topology-discovery` for ECU part number reading during Auto Scan

### Regression Tests
| Test | Vector | Expected |
|------|--------|----------|
| `VIN_Mode09` | Valid VIN response | Decoded WMI=Audi, Chassis=8P, Year=2007 |
| `VIN_UDS_F190` | Valid UDS 0xF190 response | Same decode as Mode 09 |
| `Chassis_To_Profile` | "8P" + engine "BGU" | Profile `audi-a3-8p-2007-bgu` |
| `PartNumber_LabelLookup` | "8P0 907 279 C" | 71 measuring block groups |
| `Fallback_Manual` | No VIN, no part number | UI shows PQ35 → A3 8P → BGU/BSE/CAEB |

### Unresolved Questions
- [ ] Pre-2008 vehicles without Mode 09 VIN — need KWP2000 fallback
- [ ] VIN sanitization in logs — mask format: `WAUZZZ8P07A*****`
- [ ] Profile versioning scheme — semantic version for profile + data

---

## Package 4: VAG Vehicle Catalog Architecture

**Priority**: MEDIUM — Enhances UX, leverages existing VCDS parser

### Evidence
- `VagLabelLibrary` + `VagCatalogViewModel` already implemented
- 1,189 `.lbl` files readable; 1,818 `.clb` encrypted (show "krypterad — kan inte läsas")
- Redirect resolution: exact index letter > prefix match
- Path configurable via `VcdsLabelsPath` in settings.json

### Acceptance Criteria
1. **Catalog integration** — Link from Vehicle Profile → Measuring Blocks for selected ECU
2. **Part number auto-lookup** — After Auto Scan, show measuring blocks for each identified ECU
3. **Chassis browse** — Filter by chassis prefix (e.g., "8P") in catalog UI
4. **Encrypted handling** — Clear "krypterad — kan inte läsas" for .clb targets
5. **Settings** — Show `VcdsLabelsPath` on Settings page; no folder picker in UI

### Dependencies
- `vehicle-identification` for ECU part number source
- `ecu-topology-discovery` for Auto Scan → part number flow
- Existing `VagLabelLibrary` (no changes needed)

### Regression Tests
| Test | Vector | Expected |
|------|--------|----------|
| `Catalog_PartNumberSearch` | "8P0 907 279 C" | Exact match → Highend file |
| `Catalog_ChassisBrowse` | "8P" | All 8P*.lbl files listed |
| `Catalog_RedirectChain` | 8P-09.lbl → 8P0-907-279-23-H.LBL | Followed to target |
| `Catalog_EncryptedTarget` | Redirect to .clb | Shows "krypterad — kan inte läsas" |

### Unresolved Questions
- [ ] Scaling formulas not in .lbl — how to display physical values?
- [ ] Catalog updates when user updates VCDS — cache invalidation strategy

---

## Package 5: ECU Discovery and Topology

**Priority**: HIGH — Required for multi-ECU Auto Scan (T4 gate)

### Evidence
- ODIS log: 17 KWP2000CAN20 links IDENTIFIED; Gateway (19) routes to Engine (01)
- `UdsCatalogue.cs` static, single address pair — **must replace**
- D-PDU: URID table per ECU; J2534: filter per ECU
- Address layers: Logical (VCDS block) ≠ Physical CAN ID ≠ Functional 0x7DF

### Acceptance Criteria
1. **Profile-driven ECU catalog** — Replace `UdsCatalogue.cs` with `VehicleProfile.Ecus` list
2. **Per-ECU physical addresses** — Each `EcuDefinition` has `PhysicalRequestId/ResponseId`
3. **Auto Scan algorithm** — Iterate catalog; configure link per ECU; classify result
4. **Gateway routing discovery** — Read gateway (0x7F0) for routed ECUs
5. **Link restore** — After scan, restore default (engine) address pair

### Dependencies
- `ecu-topology-discovery` skill for topology logic
- `dpdu-api` for URID table management
- `j2534-passthru` for per-ECU filter management
- `vehicle-identification` for profile selection

### Regression Tests
| Test | Vector | Expected |
|------|--------|----------|
| `AutoScan_MultiECU` | 5 ECUs: 2 success, 1 timeout, 1 negative, 1 wrong source | All classified correctly |
| `URID_Table_PerECU` | D-PDU URID with 5 entries | Each ECU addressable via CoP+URID |
| `J2534_Filter_PerECU` | J2534 filter per request | Complete payload per ECU |
| `Gateway_Routing` | Gateway 0x7F0 responds for 01, 03, 19 | Routed ECUs discovered |
| `Link_Restore` | After scan, engine read works | Default 0x7E0/0x7E8 active |

### Unresolved Questions
- [ ] DoIP topology discovery — not implemented
- [ ] Resource ID portability — read from MDF at runtime
- [ ] Dynamic gateway routing — may vary by vehicle config

---

## Package 6: OBD-II Sensor and PID Coverage

**Priority**: MEDIUM — Expands live data capability

### Evidence
- python-OBD 0.7.3 is reference only. [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review)
- Current: `ObdPidDecode.cs` partial; `LiveDataService` implemented
- VAS D-PDU OBD path limited to Modes 01, 02, 09
- Freeze Frame format deviation on VAS D-PDU (known issue)

### Acceptance Criteria
1. **PID coverage** — Extend the existing decoder using standards-backed definitions.
2. **Decode formulas** — `Func<byte[], double>` per PID (e.g., RPM: `(A*256+B)/4`)
3. **Mode 01/02/09** — Command/response parsing with validation
4. **PID support bitmap** — PID 0x00 handling for dynamic PID discovery
5. **VAG measuring blocks** — Separate from OBD PIDs; from VCDS .lbl via `VagLabelLibrary`

### Dependencies
- `automotive-library-integration` for license guidance
- `automotive-protocol-engineering` for OBD-II service implementation
- `diagnostic-quality-assurance` for PID test vectors

### Regression Tests
| Test | Vector | Expected |
|------|--------|----------|
| `PID_0x0C_RPM` | Payload `0x0C 0x1A 0xF8` | 1750 RPM |
| `PID_0x05_CoolantTemp` | Payload `0x05 0x5A` | 50°C |
| `PID_0x00_Support` | PID 0x00 response | Bitmap decoded correctly |
| `Mode02_FreezeFrame` | Valid freeze frame | Parsed without format deviation |
| `VAG_MeasuringBlock` | Engine block 001 field 1 | Metadata from .lbl (no scaling) |

### Unresolved Questions
- [ ] VAS D-PDU Freeze Frame format deviation — root cause unknown
- [ ] VAG measuring block scaling — not in .lbl; verify on vehicle

---

## Package 7: Reusable Automotive Library Integration

**Priority**: HIGH — Eliminates custom framing bugs, adds proven implementations

### Evidence
- python-udsoncan (MIT): UDS services 0x10-0x85, ISO-TP stack, NRC handling, SecurityAccess
- python-can-isotp (MIT): ISO-TP state machine, BS/STmin/WFTmax, addressing modes
- python-OBD 0.7.3 is reference only. [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review)
- All three: pure Python, MIT, no GPL dependencies
- License compliance: Preserve copyright, add to `THIRD-PARTY-NOTICES.md`

### Acceptance Criteria
1. **ISO-TP stack** — `AudiAI.Communication.Transport.IsoTp` from python-can-isotp
2. **UDS services** — `AudiAI.Communication.Uds.Services` from python-udsoncan (0x22, 0x19, 0x10, 0x27, 0x28)
3. **PID coverage** — Extend the existing PID decoder and add independent vectors.
4. **Layer separation** — Transport returns complete payload; services know nothing of framing
5. **License compliance** — `THIRD-PARTY-NOTICES.md` complete; copyright headers on ported files

### Dependencies
- `automotive-library-integration` skill for porting workflow
- `automotive-protocol-engineering` for protocol integration
- `diagnostic-quality-assurance` for wire vector tests

### Regression Tests
| Test | Vector | Expected |
|------|--------|----------|
| `IsoTP_FF_CF` | FF + 3 CF + FC.Wait | Reassembled payload |
| `IsoTP_BS0` | Block Size 0 | All CFs sent without FC |
| `UDS_22_F190` | Valid VIN request | 62 F1 90 + 17 bytes VIN |
| `UDS_19_02` | Valid DTC request | 59 02 + DTC records |
| `UDS_NRC78_Retry` | 0x78 → retry → success | Configurable retries |
| `OBD_PID_0x0C` | RPM payload | Decoded via formula |

### Unresolved Questions
- [ ] SecurityAccess (0x27) seed/key algorithms — ECU-specific, not portable
- [ ] KWP2000/TP2.0 — no MIT reference; clean-room from ACTIA/ODIS
- [ ] DoIP — no MIT reference; implement from ISO 13400 spec

---

## Cross-Package Dependencies

```
Package 7 (Library Integration)
    ├── Provides: ISO-TP, UDS services, PID database
    ├── Required by: Package 1 (D-PDU async + TP2.0), Package 2 (J2534 ISO-TP), Package 3 (VIN read), Package 6 (PIDs)
    └── Blocks: None (can start immediately)

Package 3 (Vehicle Identification)
    ├── Provides: Profile selection, VIN/part number reading
    ├── Required by: Package 1 (per-ECU URID), Package 4 (catalog lookup), Package 5 (ECU catalog)
    └── Blocks: Package 1, 4, 5

Package 5 (ECU Topology)
    ├── Provides: Multi-ECU address map, Auto Scan algorithm
    ├── Required by: Package 1 (URID table), Package 2 (J2534 filters), Package 4 (catalog auto-lookup)
    └── Blocks: Package 1, 2, 4

Package 1 (VAS 6154A Recovery)
    ├── Provides: Working D-PDU physical communication
    ├── Required by: T1 hardware gate, all physical validation
    └── Blocks: T2-T8 physical gates

Package 2 (J2534 Reliability)
    ├── Provides: Working MongoosePro communication
    ├── Required by: T2 hardware gate, alternative adapter path
    └── Blocks: T2 gate
```

---

## Recommended Execution Order

1. **Week 1-2**: Package 7 (Library Integration) — Foundation for all protocol work
2. **Week 2-3**: Package 3 (Vehicle Identification) — Enables profile-driven everything
3. **Week 3-4**: Package 5 (ECU Topology) — Enables multi-ECU Auto Scan
4. **Week 4-5**: Package 1 (VAS 6154A Recovery) — Unblocks T1 hardware gate
5. **Week 5-6**: Package 2 (J2534 Reliability) — Unblocks T2 hardware gate
6. **Week 6**: Package 6 (OBD-II PID Coverage) — Expands live data
7. **Week 6**: Package 4 (VAG Catalog) — UX enhancement

---

## Quality Gates (Per `development-roadmap.md`)

| Gate | Packages | Evidence Required |
|------|----------|-------------------|
| **T0** | All | Reproducible test baseline; Auto Scan writes to temp |
| **T1** | 1, 7 | VAS USB: CLL, URID, ECU response, cleanup |
| **T2** | 2, 7 | J2534: Channel, filter, ECU response, x86 host |
| **T3** | 3, 5 | Multiple profiles, ECU topology match |
| **T4** | 6 | Each service: negative/partial cases pass |

---

## Unresolved Cross-Cutting Questions

1. **Profile versioning** — Semantic version for profile + data + catalog?
2. **Resource ID portability** — Read MDF at runtime vs embed in profile?
3. **Cancellation semantics** — D-PDU blocking calls vs managed timeout
4. **DoIP integration** — When to implement (post-T4)?
5. **SFD/authorized writes** — Separate T8 gate; not in R3 scope