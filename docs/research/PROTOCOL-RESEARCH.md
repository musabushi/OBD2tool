# Protocol Research

Source-backed technical documentation for automotive diagnostic protocols used in DiagCore AI.

> **Confidence Levels**: Verified / Documented / Assumed / Unconfirmed (per knowledge-base/README.md)

---

## SAE J1979 / ISO 15031-5 — OBD-II / EOBD

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standards** | SAE J1979 and ISO 15031-5 for conventional emissions diagnostics. J1979DA is the digital annex. J1979-2 covers OBDonUDS. | Documented | [T1 standards and sources](T1-PROTOCOL-VALIDATION.md#research-corrections) |
| **Modes Implemented** | 01 (Live Data), 02 (Freeze Frame), 03 (Confirmed DTC), 07 (Pending DTC), 09 (Vehicle Info) | Verified (code) | ObdIIProtocol.cs, LiveDataService.cs |
| **Mode 01 PID 00** | Supported PIDs bitmap (PIDs 01-20) | Documented | J1979 §6.2 |
| **Mode 01 PID 01** | Monitor status, MIL, DTC count | Documented | J1979 §6.3 |
| **Mode 02** | Freeze Frame — PID + Frame number | Documented | J1979 §7 |
| **Mode 03/07** | Confirmed/pending emissions DTCs with no PID. VAS D-PDU rejects these locally at the current checkpoint. | Documented | J1979 §8 |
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
| **Response Pending** | NRC 0x78 — await a final reply for the outstanding request within the timing budget | Documented | ISO 14229-1 §9.4.5 |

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

### VW-Specific: MSP_VW2000LP_on_TP20 (Verified from MDF_VW.xml)

| Aspect | Value | Confidence | Source |
|--------|-------|------------|--------|
| **Resource EID** | `ID_VAS6154_TP20_CAN1_HS_OBD6_14` | Verified | MDF_VW.xml RESOURCE |
| **Resource ID** | 805502981 | Verified | MDF_VW.xml |
| **Protocol** | `MSP_VW2000LP_on_TP20` | Verified | MDF_VW.xml PROTOCOL reference |
| **Bus** | CAN1 (ISO_11898_2_DWCAN) | Verified | MDF_VW.xml BUSTYPE |
| **Pins** | 6 (HI) and 14 (LOW) | Verified | MDF_VW.xml PIN_ON_MODULE |
| **Module Type** | VAS6154A (ID=14) | Verified | MDF_VW.xml MODULETYPE |

> **Note**: VW TP2.0 (`MSP_VW2000LP_on_TP20`) is a separate connection-oriented CAN transport. The ODIS reference observed KWP2000/TP2.0 for ECU 01 on the BSE/SIMOS71 session. Applicability to the older BGU-labeled trial is unconfirmed. [ACTIA IME](https://www.ime-actia.de/en/vehicle-diagnostics/tp1-6-2-0/) · [T1 evidence](T1-PROTOCOL-VALIDATION.md)

---

## ISO 14230-2/3 — KWP2000 (Keyword Protocol 2000)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | ISO 14230-2 (Data Link), ISO 14230-3 (Application) | Documented | ISO |
| **Transport bindings** | K-Line via ISO 14230-2, or a separately selected CAN transport such as VW TP2.0. | Documented | ISO 14230-2 and SAE J2819 |
| **Initialization** | K-Line variants have their own initialization. VW TP2.0 requires CAN channel establishment. | Documented | ISO 14230-2 and ACTIA IME |

### VW TP2.0 (Transport Protocol 2.0) on CAN (Verified from MDF_VW.xml 2026-12-13)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Protocol Profile** | `MSP_VW2000LP_on_TP20` | Verified | MDF_VW.xml PROTOCOL reference in RESOURCE |
| **Resource EID** | `ID_VAS6154_TP20_CAN1_HS_OBD6_14` | Verified | MDF_VW.xml RESOURCE EID |
| **Resource ID** | 805502981 | Verified | MDF_VW.xml RESOURCE ID |
| **Short Name** | VAS6154_TP20_CAN1_HS_OBD6_14 | Verified | MDF_VW.xml |
| **Description** | CAN1 (ISO_11898_2_DWCAN) on pins 6 and 14 for protocol MSP_VW2000LP_on_TP20 | Verified | MDF_VW.xml DESCRIPTION |
| **Bus Type** | CAN1 (ISO_11898_2_DWCAN) | Verified | MDF_VW.xml BUSTYPE |
| **Pins** | 6 (HI) and 14 (LOW) | Verified | MDF_VW.xml PIN_ON_MODULE |
| **Module Type** | VAS6154A (ID=14) | Verified | MDF_VW.xml MODULETYPE |
| **Example KWP request** | `0x1A 0x9B` (example from ACTIA) | Documented | ACTIA IME |
| **Example KWP response** | `0x5A 0x9B` (example from ACTIA) | Documented | ACTIA IME |
| **ODIS evidence** | KWP2000/TP20 link identification. Exact request and channel bytes remain unconfirmed. | Verified (log) | [Sanitized ODIS summary](../knowledge-base/kwp2000-reference.md) |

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
| 0x1A | Read ECU Identification, with ECU-specific record definitions | Documented (VAG) |
| 0x21 | Read Data By Local Identifier | Documented |
| 0x22 | Read Data By Common Identifier | Documented |
| 0x23 | Read Memory By Address | Documented |
| 0x30 | Input/Output Control | Documented |

---

## VW TP1.6 (Transport Protocol 1.6)

| Aspect | Details | Confidence | Source |
|--------|---------|------------|--------|
| **Standard** | SAE J3054 / VW proprietary | Documented | SAE J3054, ACTIA IME |
| **Transport** | Connection-oriented CAN. VW OS protocol 101 is VW2000LP over TP1.6 and 104 is KWP1281 over TP1.6. A separate K-Line profile exists for KWP1281. | Documented | [SAE J3054](https://saemobilus.sae.org/standards/j3054_201501-tp16-vehicle-diagnostic-protocol) and installed VW OS MDF |
| **Use Case** | Pre-2004 VAG (Golf 4, Octavia 1U, A3 8L) | Assumed | Platform history |

> **Gap**: No implementation in DiagCore. Requires separate investigation (R3-3).

---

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
| **Tools** | odxtools (MIT upstream) — Python ODX parsing reference | Documented | GitHub |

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
    └── TP1.6 (VW)           → connection-oriented CAN transport; VW2000LP or KWP1281 profile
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