# Protocol Research

Source-backed technical documentation for automotive diagnostic protocols used in DiagCore AI.

> **Confidence Levels**: Verified / Documented / Assumed / Unconfirmed (per knowledge-base/README.md)

---

## SAE J1979 / ISO 15031-5 — OBD-II / EOBD

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | SAE J1979 (2002-04 / 2017-DA) / ISO 15031-5 | Documented | SAE Mobilus |
| **Modes Implemented** | 01 (Live Data), 02 (Freeze Frame), 03 (Confirmed DTC), 07 (Pending DTC), 09 (Vehicle Info) | Verified (code) | ObdIIProtocol.cs, LiveDataService.cs |
| **Mode 01 PID 00** | Supported PIDs bitmap (PIDs 01-20) | Documented | J1979 §6.2 |
| **Mode 01 PID 01** | Monitor status, MIL, DTC count | Documented | J1979 §6.3 |
| **Mode 02** | Freeze Frame — PID + Frame number | Documented | J1979 §7 |
| **Mode 03/07** | Confirmed/Pending DTCs (ISO 14229-1 0x19 subfunc 0x02/0x07) | Documented | J1979 §8 |
| **Mode 09** | VIN (0x02), CALID (0x04), CVN (0x06), ECU Name (0x0A) | Documented | J1979 §9 |

### PID Decoding (Verified in ObdPidDecode.cs)

| PID | Name | Formula | Units |
|-----|------|---------|-------|
| 0x04 | Engine Load | A * 100/255 | % |
| 0x05 | Coolant Temp | A - 40 | °C |
| 0x0C | RPM | (A*256 + B) / 4 | RPM |
| 0x0D | Vehicle Speed | A | km/h |
| 0x11 | Throttle Position | A * 100/255 | % |
| 0x2F | Fuel Level | A * 100/255 | % |

### Known Issues (from known-issues.md)
- Freeze Frame format deviation on VAS D-PDU
- VAS D-PDU OBD path limited to Modes 01, 02, 09
- Vehicle PID support varies — must verify per vehicle

---

## ISO 14229-1 — UDS (Unified Diagnostic Services)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | ISO 14229-1:2020 / 2023 | Documented | ISO |
| **Services Implemented** | 0x22 (ReadDataByIdentifier), 0x19/0x02 (ReadDTCByStatusMask) | Verified (code) | UdsService.cs, UdsProtocol.cs |
| **Positive Response** | Service ID + 0x40 (e.g., 0x62 for 0x22) | Documented | ISO 14229-1 Table 12 |
| **Negative Response** | 0x7F + Request SID + NRC | Documented | ISO 14229-1 Table 13 |
| **Response Pending** | NRC 0x78 — must retry | Documented | ISO 14229-1 §9.4.5 |

### Key NRCs (Negative Response Codes)

| NRC | Name | Handling |
|-----|------|----------|
| 0x10 | General Reject | Log, retry |
| 0x11 | Service Not Supported | Mark ECU as not supporting service |
| 0x12 | SubFunction Not Supported | Mark subfunction unsupported |
| 0x22 | Conditions Not Correct | Check preconditions (session, security) |
| 0x31 | Request Out Of Range | Validate DID/PID range |
| 0x78 | Response Pending | Wait, retry (configurable timeout) |
| 0x7E | SubFunction Not Supported In Active Session | Change session |

### DIDs (Data Identifiers) — Standard

| DID | Description | Length | Confidence |
|-----|-------------|--------|------------|
| 0xF190 | VIN | 17 ASCII | Verified |
| 0xF191 | Manufacturer ECU HW Number | Variable | Documented |
| 0xF193 | System Name | Variable | Documented |
| 0xF195 | ECU HW Version | Variable | Documented |
| 0xF196 | ECU SW Version | Variable | Documented |

### VAG-Specific DIDs (Unconfirmed)

| DID | Description | Notes |
|-----|-------------|-------|
| 0x01xx | Measuring Values (KWP2000 legacy mapping) | Unconfirmed |
| 0x2xxx | Adaptation Channels | Unconfirmed |
| 0x3xxx | Coding/Long Coding | Unconfirmed |

---

## ISO 15765-2 / ISO 15765-3 — ISO-TP (ISO Transport Protocol)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | ISO 15765-2:2016 / ISO 15765-3:2022 | Documented | ISO |
| **Frame Types** | Single Frame (SF), First Frame (FF), Consecutive Frame (CF), Flow Control (FC) | Documented | ISO 15765-2 §7 |
| **Addressing** | Normal (11-bit), Extended (29-bit), Mixed | Documented | ISO 15765-2 §6 |
| **PCI Bytes** | SF: 1, FF: 2, CF: 1, FC: 3 | Documented | ISO 15765-2 Table 3 |

### Flow Control Parameters

| Parameter | Typical Value | Notes |
|-----------|---------------|-------|
| **Block Size (BS)** | 0 (no limit) to 255 | 0 = send all CFs without waiting |
| **STmin** | 0-127 ms, 0xF1-0xF9 (100μs-900μs) | Minimum separation time |
| **WFTmax** | 0-255 | Wait frame transmissions max |

### J2534 ISO-TP Implementation (Verified in code)

| Aspect | Behavior | Confidence |
|--------|----------|------------|
| **Request Format** | 4-byte CAN ID (network byte order) + payload | Verified |
| **Response Filter** | Mask/pattern on CAN ID + Flow Control filter | Verified |
| **ExtraDataIndex** | = DataSize when no extra data | Verified |
| **STmin Handling** | By driver (not app) | Documented |

### D-PDU ISO-TP Implementation (Verified from MDF_VW.xml 2026-12-13)

| Aspect | Behavior | Confidence | Source |
|--------|----------|------------|--------|
| **Protocol Profile** | `ISO_15765_3_on_ISO_15765_2` (ID=2) | Verified | MDF_VW.xml PROTOCOL EID |
| **URID Table** | Maps request/response CAN IDs to logical link | Verified | Code + MDF |
| **Default Phys Req CAN ID** | 2016 (0x7E0) | Verified | MDF_VW.xml ID_CP_CanPhysReqId default |
| **Default Resp USDT CAN ID** | 2024 (0x7E8) | Verified | MDF_VW.xml ID_CP_CanRespUSDTId default |
| **Phys Request Format** | 5 (segmented 11-bit CAN) | Verified | MDF_VW.xml ID_CP_CanPhysReqFormat default |
| **Response USDT Format** | 5 (segmented 11-bit CAN) | Verified | MDF_VW.xml ID_CP_CanRespUSDTFormat default |
| **Block Size (BS)** | 0 (unlimited) | Verified | MDF_VW.xml ID_CP_BlockSize default |
| **STmin** | 0 µs | Verified | MDF_VW.xml ID_CP_StMin default |
| **Max Wait Frames** | 255 | Verified | MDF_VW.xml ID_CP_CanMaxNumWaitFrames default |
| **P2 Max** | 150 ms | Verified | MDF_VW.xml ID_CP_P2Max default |
| **P2* (Enhanced)** | 5.05 s | Verified | MDF_VW.xml ID_CP_P2Star default |

See [VW TP1.6 and TP2.0](#vw-tp16-and-tp20) for the separate VW CAN transport profiles.

---

## ISO 14230-2/3 — KWP2000 (Keyword Protocol 2000)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | ISO 14230-2 (Data Link), ISO 14230-3 (Application) | Documented | ISO |
| **K-Line profile** | KWP2000 data link uses ISO 14230-2. VW also declares application profiles for CAN transports. | Documented | [VW transport evidence](#vw-tp16-and-tp20) |
| **Initialization** | Select applicable 5-baud or fast initialization for the K-Line profile. TP2.0 connection establishment is separate. | Documented | ISO 14230-2 and [ACTIA IME](https://www.ime-actia.de/en/vehicle-diagnostics/tp1-6-2-0/) |

### KWP2000 on K-Line (Verified from MDF_VW.xml)

| Resource EID | Resource ID | Short Name | Pins | Protocol |
|--------------|-------------|------------|------|----------|
| `ID_2_VAS6154_KWP2000_KLINE1_OBD7` | 805503491 | VAS6154_KWP2000_KLINE1_OBD7 | Pin 7 (K) | ISO_14230_3_on_ISO_14230_2 |
| `ID_1_VAS6154_KWP2000_KLINE1_OBD7_15` | 805503492 | VAS6154_KWP2000_KLINE1_OBD7_15 | Pins 7, 15 (K, L) | ISO_14230_3_on_ISO_14230_2 |
| `ID_3_VAS6154_KWP2000_KLINE2_OBD15` | 805503500 | VAS6154_KWP2000_KLINE2_OBD15 | Pin 15 (K) | ISO_14230_3_on_ISO_14230_2 |

### KWP2000 Services (Subset)

| Service | Description | Confidence |
|---------|-------------|------------|
| 0x10 | Start Diagnostic Session | Documented |
| 0x1A | Candidate KWP ECU identification service | Application payload and target ECU require separate verification. [VW transport evidence](#vw-tp16-and-tp20) |
| 0x21 | Read Data By Local Identifier | Documented |
| 0x22 | Read Data By Common Identifier | Documented |
| 0x23 | Read Memory By Address | Documented |
| 0x30 | Input/Output Control | Documented |

---

## VW TP1.6 and TP2.0

| Protocol | Evidence and scope |
|---|---|
| VW TP1.6 | Connection-oriented CAN transport documented by SAE J3054. VW OS 34.0.0 declares `MSP_VW2000LP_on_TP16` (protocol 101) and `MSP_KW1281_on_TP16` (104) on CAN. Resource `805502982` for VAS6154A CAN1 pins 6/14. |
| VW TP2.0 | Separate CAN transport documented by SAE J2819. VW OS 34.0.0 declares `MSP_VW2000LP_on_TP20` (100), including VAS6154A CAN1 on pins 6/14 with resource `805502981`. ISO-TP is a different MDF protocol. Resource declaration alone establishes no ECU or route support. |
| Application payload | ACTIA's `1A 9B` and `5A 9B` example values are KWP application bytes. The exact service, route and payload for the reported SIMOS variant remain unconfirmed. |

### ODIS-Observed TP2.0 Behavior (Verified 2026-12-13)

**Source**: ODIS Service 26.0.1 `engine.log` — Audi A3 8P (test vehicle), VAS 6154A over USB, VW D-PDU 34.0.0

| ECU | Link Name | Protocol | State | Notes |
|-----|-----------|----------|-------|-------|
| Engine (01) | `LL_EnginContrModul1KWP2000CAN20` | KWP2000/TP2.0 | **COMMUNICATION** | Multiple successful responses |
| Engine (01) | UDS link | UDS/ISO-TP | **Timeout** | Tester Present timeout |
| Gateway (19) | 17 links with `KWP2000CAN20` suffix | KWP2000/TP2.0 | **IDENTIFIED** | Logical diagnostic addresses in status overview |

**Critical Finding**: On PQ35 platform (A3 8P BGU, Simos_EU_IV engine), the engine ECU communicates via **KWP2000 over TP2.0**, NOT UDS over ISO-TP. This is the primary transport for the engine controller on this platform.

**Implication for DiagCore**:
- Current D-PDU session only configures ISO-TP (`ISO_15765_3_on_ISO_15765_2`)
- Must implement TP2.0 transport (`MSP_VW2000LP_on_TP20`) with resource `805502981`
- KWP2000 services (0x1A, 0x21, 0x22, 0x18) needed for this ECU
- UDS/ISO-TP path exists for Gateway and newer ECUs

### Physical TP2.0 Verification (Diagnostics Checkpoint `e0ed0b48130fb74f60dfbe3117a8b75b70dd55b4`, 2026-12-16)

**Vehicle**: Audi A3 8P 2007, 1.6 **BSE** (engine code BSE, **not BGU**)
**ECU 01**: **SIMOS71** 1.6l 2V (not Simos_EU_IV)
**Part Number**: 06A906033EH
**Hardware Revision**: H03
**Software Version**: 9429
**Adapter**: VAS 6154A USB
**D-PDU**: VW OS 34.0.0

**Physically Verified Results**:
| Item | Result | Evidence |
|------|--------|----------|
| TP2.0 Resource Discovery | ✅ `VAS6154_TP20_CAN1_HS_OBD6_14` (protocol 100) | Runtime MDF resolution via `VwTp20Identification.HasResource()` |
| Channel Setup (STARTCOMM) | ✅ Link state 0x8052 | D-PDU status check |
| TP2.0 Channel Configuration (MDF CPM_VWTP) | DestAddr=1, TesterAddr=0, PhysIdFormat=0, PhysReqIdSetup=512, PhysRespIdSetup=513, PhysReqIdCon=1856 (0x740), PhysRespIdCon=768 (0x300) | MDF configuration parameters (not bus-captured) |
| KWP2000 Identification | ✅ `1A 9B` → `5A 9B` + 48 bytes | Byte-for-byte match with ODIS log |
| Sustained Session | ✅ 60 seconds | Controlled test |
| Controlled Reconnection | ✅ Successful | Full teardown/rebuild |
| Native Cleanup | ✅ Complete | All handles released |
| Intermittent Connect Timeout | ⚠️ One occurrence | Vendor-documented, authorized recovery |

**Critical Distinctions from Historical ODIS Log / BGU Catalog**:
- **Engine code**: **BSE** (physically verified, marketing/specification) vs **BGU** (catalog profile only) vs **Simos_EU_IV** (ODIS log diagnostic variant label)
- **ECU variant label**: **SIMOS71** (verified) — distinct from Simos_EU_IV (ODIS label for different engine code)
- **Transport**: TP2.0 channel setup uses MDF CPM_VWTP configuration parameters (DestAddr=1, TesterAddr=0, PhysReqIdCon=1856/0x740, PhysRespIdCon=768/0x300). These are **MDF configuration parameters**, not physically verified CAN identifiers from bus capture. The physical CAN identifiers on the bus were not captured/verified. They are NOT equivalent to ISO-TP CAN IDs 0x7E0/0x7E8.
- **Identification service**: KWP2000 `1A 9B` (Read ECU Identification) — confirmed by positive `5A 9B` response
- **No UDS on this ECU** — confirmed by Tester Present timeout on ISO-TP link
- **Implementation**: `VwTp20Identification.cs` + `ITp20PduApi` — runtime resource validation, TP2.0 channel setup, KWP2000 `1A 9B` identification

[SAE J3054](https://saemobilus.sae.org/standards/j3054_201501-tp16-vehicle-diagnostic-protocol) · [SAE J2819](https://saemobilus.sae.org/standards/j2819_201905-tp20-vehicle-diagnostic-protocol) · [ACTIA IME transport description](https://www.ime-actia.de/en/vehicle-diagnostics/tp1-6-2-0/) · ODIS `engine.log` (2026-12-13) · Diagnostics `b8bedfb:docs/research/T1-PROTOCOL-VALIDATION.md`, "Installed VW OS 34.0.0" · **Checkpoint `e0ed0b4` physical verification (2026-12-16)**

## KWP1281 acknowledgement on K-Line

SAE J2818 identifies Keyword Protocol 1281. On K-Line, the reviewed implementations handle block transfer with a bitwise-complement acknowledgement for each block byte except the final `0x03` terminator. Separate acknowledgement blocks can occur, for example while advancing through ECU identification data. The complement handshake and the acknowledgement block serve different purposes. This is source-level corroboration for the K-Line implementation. Baud rate, ECU applicability and timing require separate evidence. VW OS 34.0.0 declares separate K-Line (protocol 103) and TP1.6 CAN (104) variants. [SAE J2818](https://saemobilus.sae.org/standards/j2818_201905-keyword-protocol-1281) · [vwradio block routines](https://github.com/mnaberez/vwradio/blob/main/kwp1281_tool/firmware/kwp1281.c) · [GOEPEL smartCAR manual, p. 128](https://www.goepel.com/fileadmin/files/ats/manuals/SmartCAR/smartCAR_Handbuch_V1.3.pdf#page=128) · Diagnostics `b8bedfb:docs/research/T1-PROTOCOL-VALIDATION.md`, “Installed VW OS 34.0.0”

---

## Reusable MIT Test Vectors (Adapt from Upstream Libraries)

| Source | Protocol | Key Vectors to Adapt | License | Repo |
|--------|----------|---------------------|---------|------|
| **python-udsoncan tests** | UDS | All services 0x10-0x85, NRC handling, security access, session control | MIT ✅ | https://github.com/pierre-rouleau/udsoncan |
| **python-can-isotp tests** | ISO-TP | FF, CF, FC.Wait, FC.Ovflw, BS=0, STmin variations, addressing modes | MIT ✅ | https://github.com/pierre-rouleau/can-isotp |
| **Independent OBD-II vectors** | OBD-II | Mode 01/02/09 payloads and negative cases | Create from documented behavior | [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |

> **Action**: Adapt MIT test vectors to DiagCore JSON format (see DIAGNOSTICS-HANDOFF.md Capture Format). Store in `tests/TestVectors/`.

---

## Standard Conformance Test Vectors (Reference Only)

| Standard | Protocol | Format | Coverage | License | Access |
|----------|----------|--------|----------|---------|--------|
| ISO 15765-2 | ISO-TP | Standard test cases | Segmentation, flow control, addressing modes | ISO copyright | ISO |
| SAE J1979 | OBD-II | Standard test cases | Modes 01-09, PID responses, error cases | SAE copyright | SAE |
| SAE J2534 | J2534 | Test scripts | Channel mgmt, filtering, ISO15765, error handling | SAE copyright | SAE |
| ISO 14229-1 | UDS | Standard test cases | Services, NRCs, session control, security | ISO copyright | ISO |

> **DiagCore Strategy**: Adapt MIT vectors as baseline; reference standard conformance vectors for compliance verification.

## ISO 13400 — DoIP (Diagnostics over IP)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | ISO 13400-2:2019/2023 | Documented | ISO |
| **Transport** | TCP/UDP over Ethernet | Documented | ISO 13400-2 |
| **Phases** | Vehicle Identification → Routing Activation → Diagnostic | Documented | ISO 13400-2 §8 |
| **VAS 6154A Support** | MDF profile exists, TCP path incomplete in app | Documented/Assumed | MDF_VW.xml, code |

### DoIP Message Types

| Type | Payload | Confidence |
|------|---------|------------|
| Vehicle Identification Request | EID, VIN | Documented |
| Vehicle Identification Response | VIN, EID, GID, sync status | Documented |
| Routing Activation Request | Source addr, activation type | Documented |
| Routing Activation Response | Status, source/target addr | Documented |
| Diagnostic Message | UDS payload | Documented |

---

## SAE J2534 — PassThru API

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | SAE J2534-1 / J2534-2 | Documented | SAE |
| **API Functions** | PassThruOpen, Close, Connect, Disconnect, ReadMsgs, WriteMsgs, StartMsgFilter, StopMsgFilter, Set/GetProgVoltage, ReadVersion, GetLastError, Ioctl | Documented | SAE J2534-1 §8 |
| **Protocols** | ISO 9141-2, ISO 14230-4 (KWP), ISO 15765-4 (CAN), SAE J1850, ISO 14229 (UDS via ISO-TP) | Documented | SAE J2534-1 Annex A |

### ISO 15765 on J2534 (Verified)

| Aspect | Behavior | Confidence |
|--------|----------|------------|
| **Connect** | Protocol ID = ISO 15765, Rx/Tx CAN IDs, flags | Verified |
| **WriteMsgs** | Data = 4-byte CAN ID (network order) + payload | Verified |
| **ReadMsgs** | Returns complete reassembled payload | Verified |
| **Flow Control** | Handled by driver (not app) | Documented |
| **Filter** | Mask/pattern on CAN ID + FC filter | Verified |

### MongoosePro JLR Specifics

| Property | Value | Confidence |
|----------|-------|------------|
| **DLL** | `monpj432.dll` (x86) | Verified |
| **Version** | 1.1.16.0 | Verified |
| **J2534 Compliance** | PassThruOpen/Close verified | Verified (historical) |

---

## ISO 22900-2 — D-PDU API (MVCI)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | ISO 22900-2:2022 | Documented | ISO |
| **Key Functions** | PDUGetVersion, PDUGetResourceIds, PDUCreateComLogicalLink, PDUSetComParam, PDUGet/SetUniqueRespIdTable, PDUConnect/Disconnect, PDUDestroyComLogicalLink, PDUStartComPrimitive, PDUGetEventItem, PDUDestroyItem, PDUGetLastError, PDUCancelComPrimitive | Verified (exports) | PDUAPI_VW.dll, dpdu-api-reference.md |

### VW D-PDU Specifics (Verified)

| Parameter | Value | Confidence |
|-----------|-------|------------|
| **Module** | `PDUAPI_VW.dll` v34.0.0 x64 | Verified |
| **Protocol Profile** | `ISO_15765_3_on_ISO_15765_2` | Verified |
| **Physical Addressing** | Mode 1 | Verified |
| **Format** | 5 (segmented 11-bit CAN) | Documented |
| **Default Req/Resp** | 0x7E0 / 0x7E8 | Verified |
| **CLL Flags** | 4 zeroed flag bytes required | Verified (fixed in a9fba88) |
| **URID Table** | Set offline, activated on Connect | Verified |

---

## ASAM / ODX (ISO 22901)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | ISO 22901 (ODX 2.0.1 / 2.2.0) | Documented | ASAM |
| **Use Case** | Diagnostic data exchange (ECU variants, DIDs, services, parameters) | Documented | ASAM MCD-2 D |
| **Tools** | [Mercedes-Benz odxtools](https://github.com/mercedes-benz/odxtools/blob/main/LICENSE) (MIT). Assess input-data rights separately. | Documented | GitHub |

---

## SFD (Security Function Deployment)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | VW Group proprietary | Documented | erWin/ODIS Requirements |
| **Purpose** | Authorization for protected functions (coding, adaptation, flash, security access) | Documented | VW Group |
| **Requirement** | Official access path, valid credentials, current authorization | Documented | erWin |
| **DiagCore Status** | No integration — future Phase T8 | Documented | development-roadmap.md |

---

## Protocol Stack Summary (DiagCore AI)

```
Application Layer
    │
    ├── OBD-II (SAE J1979) → Modes 01, 02, 03, 07, 09
    ├── UDS (ISO 14229)    → 0x22, 0x19/0x02
    └── KWP2000 (ISO 14230) → 0x1A, 0x21, 0x22 (planned)
            │
Transport Layer
    ├── ISO-TP (ISO 15765-2) → Segmentation, Flow Control
    ├── TP2.0 (VW)           → KWP2000 on CAN
    └── TP1.6 (VW)           → separate CAN transport (unqualified)
            │
Data Link Layer
    ├── CAN (ISO 11898)      → 500 kbps HS, pins 6/14
    ├── K-Line (ISO 9141-2)  → Pin 7 (legacy)
    └── DoIP (ISO 13400)     → TCP/IP over Ethernet
            │
Adapter Abstraction
    ├── VW D-PDU API (ISO 22900-2) → VAS 6154/6154A
    ├── J2534 (SAE J2534)          → MongoosePro, generic
    └── Direct USB/WinUSB          → Experimental
```

---

## Research Gaps (Priority Order)

| Gap | Protocol | Priority | Task |
|-----|----------|----------|------|
| TP2.0 init sequence per ECU | KWP2000/TP2.0 | High | R3-7, R1-15 |
| KWP1281/TP1.6 implementation | KWP1281 | Medium | R3-3 |
| DoIP end-to-end verification | DoIP | Medium | R3-8 |
| VAG-specific DIDs/measuring values | UDS/KWP2000 | High | R1-5, R4-9 |
| CAN FD support | CAN FD | Low | R3-9 |
| SFD integration | SFD | Low | R3-13, T8 |

---

## Sources

- **Verified**: Project code (ObdIIProtocol.cs, UdsProtocol.cs, PduApi.cs, J2534NativeApi.cs), VAS 6154A USB test logs, ODIS engine.log
- **Documented**: ISO/SAE standards (referenced), MDF_VW.xml, Softing D-PDU demonstrator headers
- **Assumed**: MQB/MEB protocol stacks based on public documentation
- **Unconfirmed**: Most VAG-specific service implementations, measuring values, adaptation channels