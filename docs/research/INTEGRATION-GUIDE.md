# Research Integration Guide

Guide for integrating Phase R0-R3 research findings into DiagCore AI workspaces.

---

## Exact Files to Integrate

### New Skills (`.agents/skills/`)
| Skill | File | Purpose |
|-------|------|---------|
| `automotive-protocol-engineering` | `.agents/skills/automotive-protocol-engineering/SKILL.md` | MIT lib porting, protocol stack, service priority |
| `vehicle-identification` | `.agents/skills/vehicle-identification/SKILL.md` | VIN decode, AutoScan.txt→profile, VCDS label lookup |
| `ecu-topology-discovery` | `.agents/skills/ecu-topology-discovery/SKILL.md` | Address layers, PQ35 gateway, profile-driven catalog, Auto Scan |
| `automotive-library-integration` | `.agents/skills/automotive-library-integration/SKILL.md` | MIT porting strategy, license compliance, C# contracts |

### Upgraded Skills (`.agents/skills/`)
| Skill | File | Key Changes |
|-------|------|-------------|
| `vag-diagnostics` | `.agents/skills/vag-diagnostics/SKILL.md` | VCDS data sources, PQ35 address map, measuring constraints |
| `dpdu-api` | `.agents/skills/dpdu-api/SKILL.md` | MDF resources, ISO-TP params, CLL/URID/CoP, async wrapper |
| `j2534-passthru` | `.agents/skills/j2534-passthru/SKILL.md` | MongoosePro registry, `request+8` fix, flow control filter |
| `diagnostic-quality-assurance` | `.agents/skills/diagnostic-quality-assurance/SKILL.md` | Verification levels, test double taxonomy, error classification |

### Research Documentation (`docs/research/`)
| File | Purpose |
|------|---------|
| `README.md` | Research overview, phase status, confidence levels |
| `RESEARCH-BACKLOG.md` | 50+ tasks with status/confidence (R1-R6) |
| `SOURCE-REGISTRY.md` | All sources with versions, locations, access methods |
| `LOCAL-SOFTWARE-INVENTORY.md` | Verified VCDS, D-PDU OE/OS, MongoosePro, J2534 registry |
| `OPEN-SOURCE-LIBRARIES.md` | 8 Python libs evaluated; 3 MIT ready to port |
| `LICENSE-COMPATIBILITY.md` | MIT/Apache/BSD OK; LGPL dynamic only; GPL no |
| `VAG-VEHICLE-DATABASE.md` | Platforms, engine codes, ECU addresses, gateway topology |
| `PROTOCOL-RESEARCH.md` | Verified params from MDF, TP2.0 resource, KWP2000 K-Line |
| `IMPLEMENTATION-OPPORTUNITIES.md` | 6 code mistakes, missing capabilities, arch improvements |
| `DIAGNOSTICS-HANDOFF.md` | Actionable: MDF params, TP2.0 resource 805502981, J2534 registry |
| `APPLICATION-HANDOFF.md` | Actionable: AutoScan.txt 338 codes, VCDS parser, adapter paths |
| `R3-IMPLEMENTATION-HANDOFF.md` | 7 prioritized packages with evidence, criteria, tests |
| `R3-QUALITY-REPORT.md` | Source verification, license compliance, risk assessment |
| `R4-CORRECTION-REPORT.md` | 9 corrected protocol claims with primary sources |
| `R5-IMPLEMENTATION-READINESS.md` | Implementation readiness assessment vs baseline |
| `ELM327-REFERENCE.md` | ELM327 AT commands, STN differences, response parsing |
| `BLUETOOTH-OBD-ADAPTERS.md` | Adapter models, Windows APIs, transport matrix |
| `STN-REFERENCE.md` | STN1100/1110/1170 commands, identification, OBDLink |
| `ELM327-IMPLEMENTATION-PLAN.md` | Single confirmed transport, session reuse and adapter-managed ISO-TP |
| `ADAPTER-COMPATIBILITY-MATRIX.md` | Transport, protocol, command support per adapter |

---

## Recommended Skill Activation per Workspace

### Diagnostics/Communication Agent Workspace
```yaml
Primary Skills:
  - dpdu-api                    # VAS 6154A D-PDU communication
  - j2534-passthru             # MongoosePro JLR J2534
  - automotive-protocol-engineering  # MIT lib ports (ISO-TP, UDS, PIDs)
  - diagnostic-quality-assurance   # Test vectors, error classification
  - ecu-topology-discovery     # Multi-ECU Auto Scan, URID table

Activation Triggers:
  - Implementing D-PDU async wrapper with cancellation
  - Fixing J2534 `request + 8` address pairing
  - Porting python-udsoncan UDS services
  - Porting python-can-isotp ISO-TP stack
  - Building per-ECU URID table from profile
```

### Vehicle/Application Agent Workspace
```yaml
Primary Skills:
  - vehicle-identification      # VIN decode, profile selection, fallback
  - vag-diagnostics            # VCDS labels, AutoScan.txt, measuring values
  - ecu-topology-discovery     # Profile-driven ECU catalog
  - automotive-library-integration  # Upstream license and reuse checks
  - dotnet-wpf-engineer        # UI implementation

Activation Triggers:
  - Building vehicle identification pipeline
  - Dynamic profile loader from VCDS/part numbers
  - Live Data PID/MV selector from VCDS labels
  - Auto Scan tree with status per ECU
  - Report generation with sanitized data
```

### Cross-Cutting
```yaml
All Agents:
  - automotive-research        # Research methodology, phases, evidence standards
  - automotive-library-integration  # License compliance for MIT ports
  - diagnostic-quality-assurance    # Test vectors, regression matrix
```

### R6 diagnostics integration

Use the [ELM327/STN skill](../../.agents/skills/elm327-stn-engineering/SKILL.md) with the [implementation plan](ELM327-IMPLEMENTATION-PLAN.md) and [quality report](R6-QUALITY-REPORT.md). Identify the exact unit using the [Windows procedure](BLUETOOTH-OBD-ADAPTERS.md) before choosing one of Classic SPP, BLE GATT, Wi-Fi TCP or USB serial. Reuse existing session, OBD-II and simulator components. Hardware identification, vehicle testing, code integration and Git publishing each follow their applicable authorization.

## Research Findings Relevant to Each Agent

### Diagnostics Agent
| Finding | Source | Action |
|---------|--------|--------|
| TP2.0 resource `805502981` is declared for the VAS6154A CAN1 tuple | [Verified MDF declarations](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) | Qualify the exact ECU and route |
| TP2.0 is a distinct CAN transport. ACTIA example bytes are KWP payload. | [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) | Verify service and route for the specific ECU |
| ISO-TP params: PhysReq=0x7E0, RespUSDT=0x7E8, Format=5, BS=0, STmin=0 | MDF_VW.xml COMPARAM_REF | Configure transport layer |
| `request + 8` bug in J2534 | `ecu-addressing.md`, code review | Replace with profile address pairs |
| MongoosePro registered via OpenPort 2.0, not SAE J2534 key | Registry `HKLM\SOFTWARE\WOW6432Node\OpenPort 2.0 J2534 Drivers` | Use correct registry path for discovery |
| D-PDU `PDUStartComPrimitive` is synchronous blocking | `dpdu-api-reference.md` | Async wrapper with `PDUCancelComPrimitive` |
| URID table set offline, activated on Connect | ISO 22900-2 §8.4.28 | Build from profile per ECU |
| 17 KWP2000CAN20 links IDENTIFIED in ODIS log | `kwp2000-reference.md` | Gateway routes Engine (01) + 16 others |
| KWP1281 K-Line implementations use complemented byte acknowledgement except on the terminator | [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) | Qualify the exact ECU and transport separately |
| TP1.6 is a connection-oriented CAN transport | [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) | Keep it separate from K-Line profiles and TP2.0 |

### Application Agent
| Finding | Source | Action |
|---------|--------|--------|
| AutoScan.txt: 338 chassis codes, `8P` = address `00` | `C:\Ross-Tech\VCDS\AutoScan.txt` | Group by platform for profile picker |
| VCDS labels: 1189 `.lbl` readable, 1818 `.clb` encrypted | `VCDS-LABEL-DATA.md` | Use `VagLabelLibrary` for measuring blocks |
| Engine code NOT in VIN — must read from ECU (0xF191/0xF193) | `vehicle-identification` skill | Fallback to part number lookup |
| VAS 6154A D-PDU: `C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll` v34.0.0 | `LOCAL-SOFTWARE-INVENTORY.md` | Adapter selector shows this path |
| MongoosePro JLR: `C:\Program Files (x86)\Drew Technologies...\monpj432.dll` v1.1.16.0 | `LOCAL-SOFTWARE-INVENTORY.md` | Adapter selector shows x86 path |
| No VIN/serial in logs/shared — sanitize | `diagnostic-safety.md` | Mask: `WAUZZZ8P07A*****` |
| SAE J1979/J2012 copyrighted — implement from knowledge, don't bundle PDFs | SAE copyright policy | Purchase standards for reference |

---

## Potential Merge Conflicts

| Area | Conflict Risk | Resolution |
|------|---------------|------------|
| `UdsCatalogue.cs` static → profile-driven | HIGH | Replace with `VehicleProfile.Ecus` list; deprecate static class |
| `Vas6154PduSession.cs` sync → async | HIGH | Add `ExchangeAsync` alongside existing; mark sync obsolete |
| `J2534DiagnosticSession.cs` `request+8` fix | HIGH | Use `EcuDefinition.PhysicalResponseId` from profile |
| `AutoScanViewModel` hardcoded addresses | HIGH | Iterate `PlatformEcuCatalog` or AutoScan.txt `00` |
| Extend `ObdPidDecode.cs` | MEDIUM | Use standards-backed PID definitions and independent vectors. [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |
| `VagLabelLibrary` integration with profile | MEDIUM | Auto-lookup part number from Auto Scan result |
| `THIRD-PARTY-NOTICES.md` missing | LOW | Create before first MIT port lands |

---

## Unverified Assumptions

| Assumption | Risk | Verification Needed |
|------------|------|---------------------|
| `PDUCancelComPrimitive` unblocks `PDUStartComPrimitive` reliably | High (T1 gate) | Hardware test with VAS 6154A |
| TP2.0 initialization and application service for target ECU | Unconfirmed | Verify vehicle identity, transport resource and service independently |
| Resource ID `805502981` portable across D-PDU versions | Medium | Read from MDF at runtime |
| MongoosePro JLR works with current hardware | High (T2 gate) | `ERR_DEVICE_NOT_CONNECTED` in logs |
| `AutoScan.txt` address `00` = full scan for all PQ35/MQB | Medium | Verify on multiple platforms |
| VCDS label redirect "exact index letter > prefix" always correct | Low | Test with known part numbers |
| python-udsoncan SecurityAccess (0x27) portable | Low | ECU-specific seed/key; not portable |
| DoIP end-to-end works with VAS 6154A | Low | MDF has profile, TCP path incomplete |

---

## Recommended Next Tasks (Priority Order)

### Week 1-2: Foundation (Package 7)
- [ ] Create `THIRD-PARTY-NOTICES.md` template
- [ ] Port python-can-isotp → `AudiAI.Communication.Transport.IsoTp`
- [ ] Port python-udsoncan UDS services (0x22, 0x19, 0x10) → `AudiAI.Communication.Uds.Services`
- [ ] Extend the existing OBD-II PID decoder with standards-backed definitions
- [ ] Add wire vector tests for each ported component

### Week 2-3: Vehicle Identification (Package 3)
- [ ] Implement VIN read pipeline (Mode 09 → UDS 0xF190 fallback)
- [ ] VIN decode: WMI→manufacturer, VDS→chassis (AutoScan.txt map)
- [ ] Engine code resolution: ECU part number → VCDS label lookup
- [ ] Dynamic profile loader: scan `AudiAI.Vehicle` assembly
- [ ] Fallback UI: Platform → Model → Engine Code selection

### Week 3-4: ECU Topology (Package 5)
- [ ] Replace `UdsCatalogue.cs` with `VehicleProfile.Ecus` list
- [ ] Profile-driven ECU catalog loader
- [ ] Auto Scan algorithm: iterate catalog, configure link per ECU
- [ ] D-PDU: Build URID table from profile; J2534: filter per ECU
- [ ] Gateway routing discovery: read 0x7F0 for routed ECUs

### Week 4-5: VAS 6154A Recovery (Package 1)
- [ ] Async D-PDU wrapper: `Task.Run` + `CancellationToken` → `PDUCancelComPrimitive`
- [ ] Per-ECU URID table from profile `PhysicalRequestId/ResponseId`
- [ ] Qualify TP2.0 resource selection for the confirmed ECU and vehicle
- [ ] Error classification: Timeout/TransportError/NegativeResponse/ResponsePending/InvalidResponse/ValidEmpty/Success
- [ ] CoP+URID correlation verification

### Week 5-6: J2534 Reliability (Package 2)
- [ ] Fix `request + 8` → profile `PhysicalRequestId/ResponseId`
- [ ] Per-ECU channel or dynamic filter management
- [ ] Flow control filter always installed; verify complete payload
- [ ] `StopMsgFilter` in `finally`; error classification
- [ ] x86 host IPC health checks

### Week 6: Coverage & UX (Packages 6, 4)
- [ ] OBD-II PID coverage with independent vectors
- [ ] VAG measuring blocks from VCDS `.lbl` via `VagLabelLibrary`
- [ ] Catalog auto-lookup after Auto Scan
- [ ] Report generation with sanitized data

---

## Integration Checklist

- [ ] All 10 skills under `.agents/skills/` with valid frontmatter
- [ ] All 13 research docs in `docs/research/`
- [ ] No production source code modified (verified `git diff`)
- [ ] No secrets/VINs/credentials in research files (verified)
- [ ] License compliance: MIT libs only; GPL/LGPL documented as reference-only
- [ ] MDF resource IDs distinguished from runtime-discovered
- [ ] Async wrapper does NOT claim to cancel blocking native calls
- [ ] MongoosePro JLR associated with OpenPort 2.0 registry, not SAE J2534
- [ ] VCDS catalog references distinguished from verified vehicle support
- [ ] Git status clean except skills and research docs

---

## Git Diff Summary

```bash
# Modified existing skills (4):
M .agents/skills/diagnostic-quality-assurance/SKILL.md
M .agents/skills/dpdu-api/SKILL.md
M .agents/skills/j2534-passthru/SKILL.md
M .agents/skills/vag-diagnostics/SKILL.md

# New skills (4):
A .agents/skills/automotive-library-integration/SKILL.md
A .agents/skills/automotive-protocol-engineering/SKILL.md
A .agents/skills/ecu-topology-discovery/SKILL.md
A .agents/skills/vehicle-identification/SKILL.md

# Research skill (existing, unchanged):
  .agents/skills/automotive-research/SKILL.md

# New research documentation (13 files):
A docs/research/README.md
A docs/research/RESEARCH-BACKLOG.md
A docs/research/SOURCE-REGISTRY.md
A docs/research/LOCAL-SOFTWARE-INVENTORY.md
A docs/research/OPEN-SOURCE-LIBRARIES.md
A docs/research/LICENSE-COMPATIBILITY.md
A docs/research/VAG-VEHICLE-DATABASE.md
A docs/research/PROTOCOL-RESEARCH.md
A docs/research/IMPLEMENTATION-OPPORTUNITIES.md
A docs/research/DIAGNOSTICS-HANDOFF.md
A docs/research/APPLICATION-HANDOFF.md
A docs/research/R3-IMPLEMENTATION-HANDOFF.md
A docs/research/R3-QUALITY-REPORT.md
A docs/research/INTEGRATION-GUIDE.md
```

---

**Ready for approval. No production code modified. No hardware accessed. No protected data included.**