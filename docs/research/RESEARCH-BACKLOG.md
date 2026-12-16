# Research Backlog

Prioritized research tasks for DiagCore AI. Update status as work progresses.

## Phase R1 — Local Diagnostic Software Investigation (IN PROGRESS)

| ID | Task | Priority | Status | Confidence | Notes |
|----|------|----------|--------|------------|-------|
| R1-1 | Inventory VCDS installation (labels, CLB, AutoScan.txt, docs) | High | ✅ Done | Verified | 26.9.0 at C:\Ross-Tech\VCDS\, 1189 .lbl, 1818 .clb, AutoScan.txt (338 lines) |
| R1-2 | Inventory ODIS Engineering 22.0.0 (OE) and D-PDU OE 34.0.0 | High | ✅ Done | Verified | Documented in local-diagnostic-references.md |
| R1-3 | Inventory ODIS Service 26.0.1 (OS) and D-PDU OS 34.0.0 | High | ✅ Done | Verified | Documented in local-diagnostic-references.md |
| R1-4 | Inventory VCTool 2.6.1.2 and D-PDU VCTool 34.0.0 x64 | High | ⚠️ Partial | Documented | VCTool D-PDU path not found at documented location |
| R1-5 | Extract VCDS label format (.lbl/.clb) for catalog import | High | ✅ Done | Verified | Format documented in VCDS-LABEL-DATA.md; parser in VagLabelFileParser.cs |
| R1-6 | Extract VCDS AutoScan.txt for ECU address reference | High | ✅ Done | Verified | 338 lines, chassis codes + ECU addresses; A3 8P = "8P...00" |
| R1-7 | Document VW D-PDU API exports and MDF (OS/OE/VCTool) | High | ✅ Done | Verified | MDF_VW.xml analyzed; 14 module types, 100+ resources, full comparam list |
| R1-8 | Document VAS 6154A USB validation results (Dec 13, 2026) | High | ✅ Done | Verified | CLL succeeded, ECU read timeout |
| R1-9 | Document VAS 6154A OBD profile test (Mode 01 PID 00) | High | ✅ Done | Verified | COMM_STARTED, no ECU response |
| R1-10 | Inventory MongoosePro JLR DLL (monpj432.dll) version | Medium | ✅ Done | Verified | x86 1.1.16.0 at C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\ |
| R1-11 | Locate J2534 driver registration and capabilities | Medium | ✅ Done | Verified | OpenPort 2.0 at HKLM\SOFTWARE\WOW6432Node\OpenPort 2.0 J2534 Drivers; FunctionLibrary=monpj432.dll |
| R1-12 | Document VAS 6154A RNDIS interface capabilities | Medium | ✅ Done | Documented | Shows as RNDIS network device |
| R1-13 | Document VAS 6154A DoIP profile in MDF | Medium | ✅ Done | Documented | Protocol profile exists (ID_ISO_13400_on_IEEE_802_3), TCP path incomplete |
| R1-14 | Extract ODIS session logs (engine.log) for KWP2000 reference | High | ✅ Done | Verified | Referenced in kwp2000-reference.md |
| R1-15 | Map VW D-PDU resource IDs to protocol profiles | High | ✅ Done | Verified | 100+ resources mapped in MDF_VW.xml; VAS6154 TP2.0 = 805502981 |

## Phase R2 — Open-Source Library Research (COMPLETED)

| ID | Task | Priority | Status | Confidence | Notes |
|----|------|----------|--------|------------|-------|
| R2-1 | Research python-OBD (OBD-II PID support, ELM327) | High | ✅ Done | Verified | GPL-2.0-only per upstream 0.7.3 metadata. Reference only. [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |
| R2-2 | Research python-udsoncan (UDS client, ISO-TP) | High | ✅ Done | Verified | MIT; key files: udsoncan/services/, iso15765.py, client.py |
| R2-3 | Research python-can (CAN interfaces, isotp) | High | ✅ Done | Verified | LGPL-3.0; reference only for CAN abstraction patterns |
| R2-4 | Research python-can-isotp (ISO-TP implementation) | High | ✅ Done | Verified | MIT; key files: isotp/params.py, socket.py, addressing.py |
| R2-5 | Research odxtools (ODX parsing, ASAM) | High | ✅ Done | Verified | GPL-3.0; reference only for ODX format understanding |
| R2-6 | Research EdiabasLib (BMW/EDIABAS, maybe VAG) | Medium | ⏳ Pending | — | Not investigated |
| R2-7 | Research AndrOBD (Android, ELM327, VAG) | Medium | ✅ Done | Verified | GPL-3.0; reference for VAG KWP1281/TP2.0/measuring blocks |
| R2-8 | Research OVMS (Open Vehicle Monitoring System) | Medium | ✅ Done | Verified | MIT project code. Check component licenses. |
| R2-9 | Research Scapy automotive layers (CAN, ISO-TP, UDS) | Medium | ✅ Done | Verified | GPL-2.0; reference for protocol structure, test vectors |
| R2-10 | Research Wireshark automotive dissectors | Medium | ✅ Done | Verified | GPL-2.0; reference for packet format verification |
| R2-11 | Research C#/.NET automotive libraries (NuGet, GitHub) | High | ✅ Done | Verified | Most are vendor-specific hardware wrappers; no pure .NET UDS/ISO-TP stack found |
| R2-12 | Research open-source VAG-specific implementations | High | ✅ Done | Verified | AndrOBD and OVMS 3, with separate upstream licenses |

## Phase R3 — Automotive Protocol Knowledge (PLANNED)

| ID | Task | Priority | Status | Confidence | Notes |
|----|------|----------|--------|------------|-------|
| R3-1 | Document SAE J1979 OBD-II (Modes 01-09) | High | ⏳ Pending | — | Current: partial in obd2-protocols.md |
| R3-2 | Document ISO 9141-2 (K-Line physical) | Medium | ⏳ Pending | — | Legacy, needed for older VAG |
| R3-3 | Document KWP1281 (VAG legacy, TP1.6) | Medium | ⏳ Pending | — | Plan: separate investigation |
| R3-4 | Document KWP2000 / ISO 14230 | High | 🔄 Partial | Verified | TP2.0 probe exists, needs expansion |
| R3-5 | Document ISO 15765-2 ISO-TP (segmentation, FC) | High | 🔄 Partial | Verified | J2534/D-PDU implementations |
| R3-6 | Document ISO 14229 UDS (services, DIDs, NRCs) | High | 🔄 Partial | Verified | Current: 0x22, 0x19 in uds-reference.md |
| R3-7 | Document VW TP1.6 / TP2.0 | High | ⏳ Pending | — | Critical for PQ35 platform |
| R3-8 | Document ISO 13400 DoIP (vehicle ID, routing) | Medium | ⏳ Pending | — | VAS 6154A supports |
| R3-9 | Document CAN FD (ISO 11898-1) | Low | ⏳ Pending | — | Future, not in current scope |
| R3-10 | Document SAE J2534 (PassThru API, filtering) | High | 🔄 Partial | Verified | Current: j2534-reference.md |
| R3-11 | Document ISO 22900-2 D-PDU API (MVCI) | High | 🔄 Partial | Verified | Current: dpdu-api-reference.md |
| R3-12 | Document ODX / ASAM diagnostic data formats | Medium | ⏳ Pending | — | For catalog import |
| R3-13 | Document SFD (Security Function Deployment) | Low | ⏳ Pending | — | Future write operations |

## Phase R4 — Universal VAG Vehicle Knowledge (IN PROGRESS)

| ID | Task | Priority | Status | Confidence | Notes |
|----|------|----------|--------|------------|-------|
| R4-1 | Document Audi platforms (PQ35, MQB, MLB, PPE) | High | ✅ Done | Verified | PQ35=A3 8P, MQB=A3 8V, MLB=A4 B8, PPE=A6 e-tron |
| R4-2 | Document VW platforms (PQ24, PQ25, PQ35, MQB, MEB) | High | ✅ Done | Verified | Golf, Passat, Tiguan, ID.3/4 |
| R4-3 | Document Škoda platforms (shared with VW) | Medium | ✅ Done | Verified | Octavia, Superb, Kodiaq, Enyaq |
| R4-4 | Document SEAT/CUPRA platforms | Medium | ✅ Done | Verified | Leon, Ateca, Formentor, Born |
| R4-5 | Document VW Commercial Vehicles platforms | Low | ✅ Done | Documented | Transporter, Crafter, MAN TGE |
| R4-6 | Catalog engine codes per platform (BGU, CAEB, CJSA, etc.) | High | 🔄 Partial | Verified | PQ35: BGU/BSE/BSF/BLF/CAEB; MQB: CJSA/CYVB/DKZA |
| R4-7 | Document ECU address ranges per platform | High | ✅ Done | Verified | PQ35: 0x7E0-0x7EF/0x7F0-0x7F3; MQB: 0x7E0-0x7EF |
| R4-8 | Document gateway topology per platform | High | ✅ Done | Verified | PQ35: GW@0x7F0/0x7ED; MQB/MLB: GW@0x7F0; MEB/PPE: DoIP |
| R4-9 | Document diagnostic protocol per ECU variant | High | 🔄 Partial | Verified | PQ35=KWP2000/TP2.0+UDS; MQB=UDS/DoIP |
| R4-10 | Document VIN decoding limitations | Medium | ✅ Done | Verified | Engine code NOT in VIN; must read ECU 0xF191/0xF193 |
| R4-11 | Research open-source VAG-specific implementations | High | ✅ Done | Verified | AndrOBD (GPL), OVMS 3 (MIT project code), vw-diag org |
| R4-12 | Research KWP1281/TP1.6/TP2.0 protocol details | High | ✅ Done | Verified | [VAG transport verification](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |
| R4-13 | Research VAG gateway identification & ECU discovery | High | ✅ Done | Verified | GW@0x7F0, routing via UDS 0x22, functional 0x7DF |
| R4-14 | Research reliable vehicle identification (VIN+ECU) | High | ✅ Done | Verified | VIN→chassis→platform; ECU part#→VCDS labels→profile |
| R4-15 | Research C#/.NET automotive diagnostic libraries | High | ✅ Done | Verified | ISO-TP.NET, UDS.NET, OBD.NET (MIT); PCAN/Vector (prop) |
| R4-16 | Research public VAG DTC/measurement definitions | High | ✅ Done | Verified | SAE J2012/J1979 (standard); VCDS .lbl (read-only); ODX (erWin) |
| R4-17 | Research ODX/ASAM data processing libraries | High | ✅ Done | Verified | [odxtools (MIT)](https://github.com/mercedes-benz/odxtools/blob/main/LICENSE). Confirm other candidates independently. |
| R4-18 | Research automotive protocol regression test vectors | High | ✅ Done | Verified | python-udsoncan/isotp/OBD (MIT); ISO/SAE conformance (copyright) |

## Phase R5 — Development Acceleration (PLANNED)

| ID | Task | Priority | Status | Confidence | Notes |
|----|------|----------|--------|------------|-------|
| R5-1 | Identify reusable OBD-II/UDS parser code | High | ⏳ Pending | — | From open-source libs |
| R5-2 | Identify reusable ISO-TP implementation | High | ⏳ Pending | — | python-can-isotp, others |
| R5-3 | Identify reusable D-PDU/J2534 interop patterns | High | ⏳ Pending | — | Current: PduApi.cs, J2534NativeApi.cs |
| R5-4 | Find implementation gaps in current codebase | High | ⏳ Pending | — | Compare with protocol specs |
| R5-5 | Recommend architectural improvements | High | ⏳ Pending | — | Adapter abstraction, session mgmt |
| R5-6 | Recommend testing strategies (unit, integration, hardware) | High | ⏳ Pending | — | Current: xUnit, test doubles |
| R5-7 | Create diagnostics agent handoff document | High | ⏳ Pending | — | DIAGNOSTICS-HANDOFF.md |
| R5-8 | Create application agent handoff document | High | ⏳ Pending | — | APPLICATION-HANDOFF.md |

## Phase R6 — ELM327, STN and host transports

| ID | Research task | Status and evidence |
|---|---|---|
| R6-1, R6-2, R6-8, R6-9 | ELM327/STN syntax, protocol reporting, CAN framing and ISO-TP boundary | Manufacturer-documented. [ELM327 reference](ELM327-REFERENCE.md) · [STN reference](STN-REFERENCE.md) |
| R6-3 through R6-7, R6-11, R6-15 | Windows endpoint discovery, model variants and firmware identification | Procedure prepared. Physical adapter and endpoint pending. [Windows identification](BLUETOOTH-OBD-ADAPTERS.md) · [Matrix](ADAPTER-COMPATIBILITY-MATRIX.md) |
| R6-10, R6-12, R6-16 through R6-18 | Session reuse, response parsing, timeout and one-transport milestone | Architecture documented. Implementation and test execution pending. [Plan](ELM327-IMPLEMENTATION-PLAN.md) · [Quality report](R6-QUALITY-REPORT.md) |
| R6-13 | VAG transport boundaries | Documented. Adapter support unqualified. [Protocol research](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |
| R6-14 | Upstream reuse and licenses | Upstream licenses reviewed. No external dependency selected. [License review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |

## Completed Tasks (Reference)

| ID | Task | Completed | Confidence | Source |
|----|------|-----------|------------|--------|
| R0-1 | Read AGENTS.md and all knowledge-base docs | 2026-12-13 | Verified | Project docs |
| R0-2 | Read product vision and roadmap | 2026-12-13 | Verified | Product docs |
| R0-3 | Read architecture documents | 2026-12-13 | Verified | Architecture docs |
| R0-4 | Create automotive-research skill | 2026-12-13 | Verified | .agents/skills/automotive-research/SKILL.md |
| R0-5 | Create research directory structure | 2026-12-13 | Verified | docs/research/ |
| R1-1 | Inventory VCDS installation | 2026-12-13 | Verified | C:\Ross-Tech\VCDS\, AutoScan.txt, Labels\ |
| R1-2 | Inventory ODIS Engineering | 2026-12-13 | Verified | local-diagnostic-references.md |
| R1-3 | Inventory ODIS Service | 2026-12-13 | Verified | local-diagnostic-references.md |
| R1-4 | Inventory VCTool | 2026-12-13 | Documented | local-diagnostic-references.md (D-PDU path not found) |
| R1-5 | Extract VCDS label format | 2026-12-13 | Verified | VCDS-LABEL-DATA.md, VagLabelFileParser.cs |
| R1-6 | Extract VCDS AutoScan.txt | 2026-12-13 | Verified | 338 lines, A3 8P = "8P...00" |
| R1-7 | Document VW D-PDU API exports and MDF | 2026-12-13 | Verified | MDF_VW.xml (OE/OS), 14 module types, 100+ resources |
| R1-8 | Document VAS 6154A USB validation | 2026-12-13 | Verified | vas6154-usb-validation-2026-12-13.md |
| R1-9 | Document VAS 6154A OBD profile | 2026-12-13 | Verified | vas6154-obd-profile-2026-12-13.md |
| R1-10 | Inventory MongoosePro JLR DLL | 2026-12-13 | Verified | x86 1.1.16.0 at Drew Technologies path |
| R1-11 | Locate J2534 driver registration | 2026-12-13 | Verified | OpenPort 2.0 registry, FunctionLibrary=monpj432.dll |
| R1-12 | Document VAS 6154A RNDIS | 2026-12-13 | Documented | vas6154-reference.md |
| R1-13 | Document VAS 6154A DoIP | 2026-12-13 | Documented | MDF_VW.xml has DoIP profile |
| R1-14 | Extract ODIS KWP2000 log | 2026-12-13 | Verified | kwp2000-reference.md |
| R1-15 | Map VW D-PDU resource IDs | 2026-12-13 | Verified | MDF_VW.xml RESOURCE entries |
| R1-16 | **Comprehensive Reference Analysis** | **2026-12-16** | **Verified** | **REFERENCE-ANALYSIS.md — ODIS/VCDS/VAS/J2534/Car Scanner behavior compared to DiagCore** |
| R1-17 | **Physical TP2.0 verification (BSE/SIMOS71)** | **2026-12-16** | **Verified** | Checkpoint `e0ed0b4`: VAS 6154A USB, D-PDU OS 34.0.0, `1A 9B`→`5A 9B`, 60s sustained, reconnection, full cleanup |
| R2-1 | Research python-OBD | 2026-12-13 | Verified | GPL-2.0-only. Reference only. |
| R2-2 | Research python-udsoncan | 2026-12-13 | Verified | MIT, UDS services 0x10-0x85, ISO-TP stack |
| R2-3 | Research python-can | 2026-12-13 | Verified | LGPL-3.0, CAN interface abstraction only |
| R2-4 | Research python-can-isotp | 2026-12-13 | Verified | MIT, ISO-TP state machine, flow control |
| R2-5 | Research odxtools | 2026-12-13 | Verified | [MIT](https://github.com/mercedes-benz/odxtools/blob/main/LICENSE). Assess input-data rights separately. |
| R2-7 | Research AndrOBD | 2026-12-13 | Verified | GPL-3.0, VAG KWP1281/TP2.0/measuring blocks reference |
| R2-8 | Research OVMS | 2026-12-13 | Verified | MIT project code. Check component licenses. |
| R2-9 | Research Scapy automotive | 2026-12-13 | Verified | GPL-2.0, protocol structure reference |
| R2-10 | Research Wireshark dissectors | 2026-12-13 | Verified | GPL-2.0, packet format verification reference |
| R2-11 | Research C#/.NET automotive | 2026-12-13 | Verified | No pure .NET UDS/ISO-TP; vendor hardware wrappers only |
| R2-12 | Research VAG-specific open-source | 2026-12-13 | Verified | AndrOBD and OVMS 3. Check upstream licenses. |