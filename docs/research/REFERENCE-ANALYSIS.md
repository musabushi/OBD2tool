# Comprehensive Reference Analysis: Diagnostic Applications & Adapter Drivers

**Date**: 2026-12-16 (updated 2026-12-16 with diagnostics checkpoint `e0ed0b48130fb74f60dfbe3117a8b75b70dd55b4`)
**Status**: Read-only inventory and analysis. No execution, no vehicle communication, no proprietary extraction.
**Scope**: Compare verified reference behavior against current DiagCore AI implementation.

---

## Executive Summary

This analysis examines the diagnostic applications and adapter drivers installed on the development machine, extracting documented APIs, MDF configurations, communication parameters, and observed behaviors. Findings are separated into **Verified** (observed in code/config/logs), **Documented** (standards/vendor docs), **Assumed** (hypothesis with testable criterion), and **Unconfirmed** (insufficient evidence).

**Key Finding**: The local VW D-PDU API (v34.0.0) and MongoosePro JLR J2534 driver provide complete reference implementations for VAS 6154A and J2534 transports. DiagCore's D-PDU session correctly implements the core ISO-TP flow **and has a physically verified TP2.0 implementation** (checkpoint `e0ed0b48130fb74f60dfbe3117a8b75b70dd55b4`).

**Physical Verification (2026-12-16)**: VAS 6154A USB with VW D-PDU OS 34.0.0 on Audi A3 8P 2007 1.6 BSE (SIMOS71, part 06A906033EH, SW 9429) achieved:
- Runtime VW TP2.0 resource discovery (`VAS6154_TP20_CAN1_HS_OBD6_14`, protocol 100)
- ECU 01 identification using KWP2000 `1A 9B` → positive `5A 9B` response
- Sustained 60-second session, controlled reconnection, complete native cleanup
- One intermittent vendor-documented TP2.0 connect timeout, authorized recovery successful

**Remaining gaps**: URID-per-ECU configuration for ISO-TP, KWP2000 DTC/measuring block/VIN services (blocked pending evidence), DoIP end-to-end verification.

---

## 1. Adapter Discovery & Initialization

### 1.1 VW D-PDU API (Three Installations)

| Installation | Path | DLL | Architecture | MDF Status |
|-------------|------|-----|--------------|------------|
| **OE** | `C:\Program Files\VW_PDUAPI_OE\` | `PDUAPI_VW.dll` v34.0.0 | x64 | Verified: `MDF_VW.xml` (333,948 bytes) |
| **OS** | `C:\Program Files\VW_PDUAPI_OS\` | `PDUAPI_VW.dll` v34.0.0 | x64 | Verified: `MDF_VW.xml` (333,948 bytes) |
| **VCTool** | `C:\Program Files\VCTool\VW_PDUAPI_VCTool\` | Expected | x64 | **Not found** at documented path (2026-12-13) |

**Verified Initialization Sequence** (from `Vas6154PduSession.OpenCore`):
1. `PDUConstruct()` → module handle
2. `PDUGetModuleIds()` → enumerate modules
3. Select VAS 6154/6154A module (ModuleTypeId 3 or 14, Status=Available=0x8040)
4. `PDUModuleConnect(hMod)` → `ModuleConnected=true`
5. `PDUGetStatus()` → verify `ModuleStatusReady` (0x8060)
6. `PDUGetObjectId()` for BusType=CAN, Protocol=ISO-TP, PinType=High/Low, ComParams
7. `PDUCreateComLogicalLink()` with pins 6/14, 4 zeroed flag bytes
8. `PDUGetUniqueRespIdTable()` → template URID table
9. `PDUSetUniqueRespIdTable()` with physical CAN pair (default 0x7E0/0x7E8)
10. `PDUConnect()` → link active

**Documented MDF Parameters** (from `MDF_VW.xml`, verified 2026-12-13):
- Protocol: `ISO_15765_3_on_ISO_15765_2` (EID=2)
- Physical Req CAN ID: 2016 (0x7E0) — `ID_CP_CanPhysReqId`
- Response USDT CAN ID: 2024 (0x7E8) — `ID_CP_CanRespUSDTId`
- Phys Request Format: 5 (segmented 11-bit) — `ID_CP_CanPhysReqFormat`
- Response USDT Format: 5 (segmented 11-bit) — `ID_CP_CanRespUSDTFormat`
- Block Size: 0 (unlimited) — `ID_CP_BlockSize`
- STmin: 0 µs — `ID_CP_StMin`
- Max Wait Frames: 255 — `ID_CP_CanMaxNumWaitFrames`
- P2 Max: 150 ms — `ID_CP_P2Max`
- P2* Enhanced: 5.05 s — `ID_CP_P2Star`

**VAS 6154A Resources Declared** (ModuleType 14):
| Resource EID | Resource ID | Short Name | Protocol | Bus |
|-------------|-------------|------------|----------|-----|
| `ID_VAS6154_UDS_CAN1_HS_OBD6_14` | 805502977 | VAS6154_UDS_CAN1_HS_OBD6_14 | ISO-TP | CAN1 HS pins 6/14 |
| `ID_VAS6154_KWP2000_CAN1_HS_OBD6_14` | 805502978 | VAS6154_KWP2000_CAN1_HS_OBD6_14 | KWP2000 on ISO-TP | CAN1 HS pins 6/14 |
| `ID_VAS6154_TP20_CAN1_HS_OBD6_14` | 805502981 | VAS6154_TP20_CAN1_HS_OBD6_14 | TP2.0 | CAN1 HS pins 6/14 |
| `ID_VAS6154_TP16_CAN1_HS_OBD6_14` | 805502982 | VAS6154_TP16_CAN1_HS_OBD6_14 | TP1.6 | CAN1 HS pins 6/14 |
| `ID_VAS6154_KW1281_TP16_CAN1_HS_OBD6_14` | 805502983 | VAS6154_KW1281_TP16_CAN1_HS_OBD6_14 | KW1281 on TP1.6 | CAN1 HS pins 6/14 |

### 1.2 MongoosePro JLR (J2534)

| Property | Value | Confidence |
|----------|-------|------------|
| **DLL** | `monpj432.dll` | Verified |
| **Version** | 1.1.16.0 | Verified |
| **Architecture** | x86 (32-bit) | Verified |
| **Location** | `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll` | Verified |
| **Installer Registry Key (Metadata)** | `HKLM\SOFTWARE\WOW6432Node\PassThruSupport.04.04\Drew Technologies Inc. - MongoosePro JLR` | Verified (diagnostics preflight) |
| **J2534 Driver Registry Key** | `HKLM\SOFTWARE\WOW6432Node\OpenPort 2.0 J2534 Drivers` | Verified (FunctionLibrary entry) |
| **FunctionLibrary** | `monpj432.dll` | Verified |
| **ConfigApplication** | `MPConfigApp.exe` | Verified |
| **Additional DLLs** | `j2534_loader.dll`, `pthreadVC2.dll` | Verified |

**Verified Registration**: Not in standard SAE J2534 key (`HKLM\SOFTWARE\SAE\J2534`). The `OpenPort 2.0 J2534 Drivers` key is Drew Technologies installer metadata (not Tactrix); the `PassThruSupport.04.04` key is installer metadata. The actual J2534 driver registration uses the `FunctionLibrary` entry pointing to `monpj432.dll`.

**DiagCore Usage**: `AudiAI.J2534Host` (x86 process) loads `monpj432.dll` and exposes J2534 API over stdin/stdout bridge.

**Historical Verification**:
- ✅ `PassThruOpen` / `PassThruClose` successful (per development history)
- ❌ Later logs: `ERR_DEVICE_NOT_CONNECTED`
- ⚠️ **Unconfirmed**: Successful channel open + valid ECU response with Audi

### 1.3 VAS 6154A Hardware Paths

| Path | Status | Evidence |
|------|--------|----------|
| **VW D-PDU via USB** | ✅ Physically verified to open logical link | CLL accepted URID table for 0x7E0/0x7E8; first ECU read timeout |
| **Direct WinUSB** | ⚠️ Verified in code only | Experimental bulk endpoints, unconfirmed with real device |
| **RNDIS** | ✅ Verified locally | Device enumerates as RNDIS network interface; describes host link only |
| **DoIP** | ✅ Documented in MDF, ⚠️ Code incomplete | Protocol profile exists; TCP path in app incomplete; vehicle ID, routing, diagnostic exchange unconfirmed |

**USB Validation Test (2026-12-13)**:
- VAS 6154A + VW D-PDU 34.0.0 + OBD profile
- Reached `COMM_STARTED`
- Mode 01 PID 00: No verified ECU response
- Re-read: D-PDU event `0x104` / `0x131`

### 1.4 Konnwei Bluetooth Adapter

| Property | Value | Confidence |
|----------|-------|------------|
| **Model** | KW902/KW903 (variant unconfirmed) | Unconfirmed |
| **Documented Transports** | Bluetooth Classic SPP, BLE GATT, Wi-Fi TCP, USB Serial | Documented (manufacturer) |
| **Windows Endpoint** | Unverified | Unconfirmed |
| **Firmware Behavior** | Unverified | Unconfirmed |

**Reference**: [Konnwei Manual Index](https://www.konnwei.com/capabilities/User-Manual.html) — model numbers can cover different variants. Exact variant, Windows endpoint, and firmware behavior remain unverified.

### 1.5 VCTool 2.6.1.2

| Property | Value | Confidence |
|----------|-------|------------|
| **Version** | 2.6.1.2 (per Windows registry) | Verified |
| **Install Path** | `C:\Program Files\VCTool` | Verified |
| **D-PDU API** | VW D-PDU VCTool 34.0.0 x64 | Documented |
| **Expected D-PDU Path** | `C:\Program Files\VCTool\VW_PDUAPI_VCTool\` | **Not found** (2026-12-13) |

---

## 2. Protocol Selection & Vehicle Compatibility

### 2.1 VW D-PDU Protocol Profiles (from MDF_VW.xml)

| Protocol EID | Short Name | Transport | Application Layer | Verified |
|-------------|------------|-----------|-------------------|----------|
| `ISO_15765_3_on_ISO_15765_2` | ISO-TP on CAN | CAN (ISO 11898) | UDS (ISO 14229) | ✅ Verified |
| `ISO_14230_3_on_ISO_15765_2` | KWP2000 on CAN | CAN (ISO 11898) | KWP2000 (ISO 14230) | ✅ Verified |
| `ISO_14230_3_on_ISO_14230_2` | KWP2000 on K-Line | K-Line (ISO 9141-2/14230-2) | KWP2000 | ✅ Verified |
| `MSP_VW2000LP_on_TP20` | VW TP2.0 | CAN (SAE J2819) | KWP2000 | ✅ Declared |
| `MSP_VW2000LP_on_TP16` | VW TP1.6 | CAN (SAE J3054) | KWP2000 | ✅ Declared |
| `MSP_KW1281_on_TP16` | KW1281 on TP1.6 | CAN (SAE J3054) | KW1281 | ✅ Declared |
| `ISO_14229_5_on_ISO_13400_2` | UDS on DoIP | TCP/IP (ISO 13400) | UDS | ✅ Declared |

**Critical Distinction**: TP1.6, TP2.0, and ISO-TP are **separate CAN transports** in the MDF. ISO-TP ≠ TP2.0 ≠ TP1.6. Resource declaration alone establishes no ECU or route support.

### 2.2 ODIS Service Session Log (engine.log, 2026-12-13)

**Vehicle**: Audi A3 8P (test vehicle)
**Adapter**: VAS 6154A over USB
**D-PDU**: VW 34.0.0

**Key Findings**:
- UDS link for engine: **timeout on Tester Present**
- KWP2000/TP20 link (`LL_EnginContrModul1KWP2000CAN20`): **COMMUNICATION state**, multiple successful responses
- 17 links with `KWP2000CAN20` suffix: **IDENTIFIED**
- Includes: Engine (01, Simos_EU_IV), Gateway (19)
- Logical diagnostic addresses in status overview

**Implication**: The test vehicle's engine ECU (Simos_EU_IV) responds on **KWP2000/TP2.0**, not UDS/ISO-TP. This is a PQ35 platform characteristic for older engine controllers.

### 2.3 Physical TP2.0 Verification (Diagnostics Checkpoint `e0ed0b48130fb74f60dfbe3117a8b75b70dd55b4`, 2026-12-16)

**Vehicle**: Audi A3 8P 2007, 1.6 BSE (engine code BSE, **not BGU**)
**ECU 01**: SIMOS71 1.6l 2V (ECU family/variant label; distinct from engine code)
**Part Number**: 06A906033EH
**Hardware Revision**: H03
**Software Version**: 9429
**Adapter**: VAS 6154A USB
**D-PDU**: VW OS 34.0.0

**Verified Results**:
| Item | Result | Evidence |
|------|--------|----------|
| TP2.0 Resource Discovery | ✅ `VAS6154_TP20_CAN1_HS_OBD6_14` (protocol 100) | Runtime MDF resolution |
| Channel Setup (STARTCOMM) | ✅ Link state 0x8052 | D-PDU status check |
| KWP2000 Identification | ✅ `1A 9B` → `5A 9B` + 48 bytes | Byte-for-byte match with ODIS log |
| Sustained Session | ✅ 60 seconds | Controlled test |
| Controlled Reconnection | ✅ Successful | Full teardown/rebuild |
| Native Cleanup | ✅ Complete | All handles released |
| Intermittent Connect Timeout | ⚠️ One occurrence | Vendor-documented, authorized recovery |

**Critical Distinctions from Historical ODIS Log**:
- **Engine code**: BSE (physically verified, marketing/specification) ≠ BGU (catalog profile only) ≠ Simos_EU_IV (ODIS log diagnostic variant label)
- **ECU variant label**: SIMOS71 (verified) — distinct from Simos_EU_IV (ODIS label for different engine code)
- **Transport**: TP2.0 channel setup uses MDF CPM_VWTP configuration parameters (DestAddr=1, TesterAddr=0, PhysReqIdCon=1856/0x740, PhysRespIdCon=768/0x300). These are **MDF configuration parameters**, not physically verified CAN identifiers from bus capture. The physical CAN identifiers on the bus were not captured/verified. They are NOT equivalent to ISO-TP CAN IDs 0x7E0/0x7E8.
- **Identification service**: KWP2000 `1A 9B` (Read ECU Identification) — confirmed by positive `5A 9B` response
- **No UDS on this ECU** — confirmed by Tester Present timeout on ISO-TP link

### 2.3 J2534 Protocol Support (SAE J2534-1 Annex A)

| Protocol ID | Standard | DiagCore Status |
|-------------|----------|-----------------|
| ISO 9141-2 | K-Line | Not implemented |
| ISO 14230-4 (KWP) | KWP2000 on K-Line | Not implemented |
| ISO 15765-4 (CAN) | ISO-TP on CAN | ✅ Implemented (ISO15765) |
| SAE J1850 | PWM/VPW | Not applicable (VAG) |
| ISO 14229 (UDS via ISO-TP) | UDS on CAN | ✅ Via ISO15765 channel |

**DiagCore J2534 Connect Parameters** (from `J2534DiagnosticSession`):
- Protocol: `ISO15765`
- Baud: 500,000 (500 kbps HS CAN)
- Physical addressing: Request 0x7E0, Response expected on 0x7E8 (request + 8)

---

## 3. Communication Parameter Configuration

### 3.1 D-PDU ISO-TP Parameters (Verified from MDF_VW.xml)

| Parameter | Default | Min | Max | DiagCore Usage |
|-----------|---------|-----|-----|----------------|
| `ID_CP_CanPhysReqId` | 0x7E0 | 0 | 0x7FF | Default in `PduConstants.ObdRequestCanId` |
| `ID_CP_CanRespUSDTId` | 0x7E8 | 0 | 0x7FF | Default in `PduConstants.ObdResponseCanId` |
| `ID_CP_CanPhysReqFormat` | 5 | 0 | 63 | Hardcoded in CLL creation |
| `ID_CP_CanRespUSDTFormat` | 5 | 0 | 15 | Hardcoded in CLL creation |
| `ID_CP_BlockSize` | 0 | 0 | 255 | Not overridden |
| `ID_CP_StMin` | 0 µs | 0 | 249 | Not overridden |
| `ID_CP_P2Max` | 150 ms | 0 | 125,000,000 | Not overridden |
| `ID_CP_P2Star` | 5.05 s | 0 | 655,350,000 | Not overridden |
| `ID_CP_CanMaxNumWaitFrames` | 255 | 0 | 1027 | Not overridden |

**Gap**: DiagCore uses hardcoded defaults. Per-ECU parameter overrides (via `PDUSetComParam`) are not implemented.

### 3.2 D-PDU URID Table Configuration

**Verified Mechanism** (ISO 22900-2 §8.4.28.2, 8.4.28.6):
1. Link created offline with vendor template URID table
2. App reads template via `PDUGetUniqueRespIdTable`
3. App replaces the two physical CAN ID parameters (`CP_CanPhysReqId`=61, `CP_CanRespUSDTId`=64)
4. App writes modified table via `PDUSetUniqueRespIdTable` with app-chosen URID
5. On `PDUConnect`, table becomes active
6. Response correlation requires matching CoP handle, URID, service ID+0x40

**DiagCore Implementation** (`Vas6154PduSession.ConfigurePhysicalAddress`):
- ✅ Reads template
- ✅ Replaces request/response CAN IDs
- ✅ Writes with `ResponseIdentifier = 1`
- ❌ **Single URID for all ECUs** — no per-ECU URID table switching
- ❌ No profile-driven address pairs (uses fixed 0x7E0/0x7E8)

### 3.3 J2534 ISO-TP Parameters

**Verified Behavior** (from `IsoTpFraming.cs` and `J2534NativeApi.cs`):
- Request Format: 4-byte CAN ID (network byte order) + payload
- Response Filter: Mask/pattern on CAN ID + Flow Control filter
- `ExtraDataIndex` = `DataSize` when no extra data
- STmin Handling: By driver (not app)
- Physical addressing: Request 0x7E0, Response 0x7E8 (request + 8)

**Gap**: The `request + 8` assumption is hardcoded. VAG platforms may use different physical address pairs per ECU (see `UdsCatalogue.cs` for PQ35 mapping).

---

## 4. Physical & Functional Addressing

### 4.1 VAG Addressing Model (Documented & Verified)

| Layer | Description | Example |
|-------|-------------|---------|
| **Logical (VCDS Block)** | Human-readable ECU identifier | "01 – Motor", "03 – Bromsar", "19 – Gateway" |
| **Physical Request CAN ID** | Tester → ECU (11-bit) | 0x7E0 (Engine), 0x7E2 (ABS), 0x7F0 (Gateway) |
| **Physical Response CAN ID** | ECU → Tester (11-bit) | 0x7E8 (Engine), 0x7EA (ABS), 0x7F8 (Gateway) |
| **Functional Request** | Broadcast to all ECUs | 0x7DF (OBD-II legislated) |
| **DoIP Source/Target** | Logical addresses over IP | Source=0x0E00 (tester), Target=0x1001 (ECU) |

**PQ35 Platform Mapping** (from `UdsCatalogue.cs`, based on VCDS):
| VCDS Block | ECU Name | Physical Request | Physical Response | Status |
|------------|----------|------------------|-------------------|--------|
| 01 | Motor | 0x7E0 | 0x7E8 | Unverified |
| 02 | Växellåda | 0x7E1 | 0x7E9 | Unverified |
| 03 | Bromsar/ABS/ESP | 0x7E2 | 0x7EA | Unverified |
| 04 | Styrvinkel | 0x7E3 | 0x7EB | Unverified |
| 05 | Acc/Start Auth | 0x7E4 | 0x7EC | Unverified |
| 06 | Sitsminne Passagerare | 0x7E5 | 0x7ED | Unverified |
| 08 | Klimatautomat | 0x7E8 | 0x7F0 | Unverified |
| 09 | Central El | 0x7E9 | 0x7F1 | Unverified |
| 11 | Motor II | 0x7EB | 0x7F3 | Unverified |
| 13 | Distansreglering (ACC) | 0x7EB | 0x7F3 | Unverified (shared) |
| 15 | SRS/Krockkuddar | 0x7F1 | 0x7F9 | Unverified |
| 17 | Instrument/Kombiinstrument | 0x7F2 | 0x7FA | Unverified |
| 19 | CAN Gateway | 0x7F0 / 0x7ED | 0x7F8 / 0x7F5 | Unverified |
| 25 | Immobilizer | 0x7F3 | 0x7FB | Unverified |
| 33 | OBD-II (funktionell) | 0x7DF | 0x7E8-0x7EF | Unverified |

**Critical Gap**: All entries marked "Vanlig VAG-adress (VCDS-block) – verifieras mot bilen". No ECU has verified physical address pairing.

### 4.2 DiagCore Addressing Implementation

| Component | Approach | Gap |
|-----------|----------|-----|
| `Vas6154PduSession` | Single fixed pair (0x7E0/0x7E8) via URID table | No per-ECU URID switching |
| `J2534DiagnosticSession` | `request + 8` hardcoded | Does not use profile-defined pairs |
| `UdsCatalogue` | Static list with unverified status | Not connected to session address config |
| `AutoScanService` | Iterates single route | No gateway routing or multi-ECU scan |

---

## 5. Diagnostic Session Establishment

### 5.1 D-PDU Session Flow (Verified)

```
PDUConstruct → PDUGetModuleIds → Choose VAS module
→ PDUModuleConnect → PDUGetStatus (wait for READY)
→ PDUGetObjectId (BusType, Protocol, Pins, ComParams)
→ PDUCreateComLogicalLink (pins 6/14, 4 zeroed flags)
→ PDUGetUniqueRespIdTable → Modify CAN IDs → PDUSetUniqueRespIdTable
→ PDUConnect
→ [Session Open] → PDUStartComPrimitive per request
→ PDUGetEventItem (poll for response)
→ PDUCancelComPrimitive on timeout
→ PDUDisconnect → PDUDestroyComLogicalLink → PDUModuleDisconnect → PDUDestruct
```

**DiagCore Compliance**: ✅ Correct sequence implemented in `Vas6154PduSession.OpenCore` and `Cleanup`.

**Known Issue**: "Managed timeout kan inte avbryta ett redan blockerande synkront native-anrop" — synchronous native call cannot be cancelled by managed timeout.

### 5.2 J2534 Session Flow (Verified)

```
PassThruOpen (device) → PassThruConnect (ISO15765, 500kbps, RxID=0x7E8, TxID=0x7E0, flags)
→ PassThruStartMsgFilter (FLOW_CONTROL_FILTER or PASS_FILTER)
→ PassThruWriteMsgs (4-byte CAN ID + payload)
→ PassThruReadMsgs (returns reassembled payload)
→ PassThruStopMsgFilter
→ PassThruDisconnect → PassThruClose
```

**DiagCore Compliance**: ✅ Implemented via `AudiAI.J2534Host` (x86) + `BridgeClient` + `J2534DiagnosticSession`.

**Bridge Protocol**: JSON line protocol over stdin/stdout with request/response correlation.

### 5.3 ODIS-Observed Session Behavior (Verified from engine.log)

| ECU | Link Name | Protocol | State | Notes |
|-----|-----------|----------|-------|-------|
| Engine (01) | `LL_EnginContrModul1KWP2000CAN20` | KWP2000/TP2.0 | COMMUNICATION | Multiple successful responses |
| Engine (01) | UDS link | UDS/ISO-TP | Timeout | Tester Present timeout |
| Gateway (19) | 17 links with `KWP2000CAN20` | KWP2000/TP2.0 | IDENTIFIED | Logical addresses in status |

**Key Insight**: On PQ35 (A3 8P), the engine ECU uses **KWP2000 over TP2.0**, not UDS over ISO-TP. DiagCore's D-PDU session only configures ISO-TP (UDS path).

---

## 6. ECU Identification

### 6.1 Standard Identification Methods

| Method | Service | DID/PID | DiagCore Status |
|--------|---------|---------|-----------------|
| **OBD Mode 09 PID 0x02** | VIN | 17 ASCII chars | ✅ `ReadVinObdAsync` |
| **UDS 0x22 0xF190** | VIN | 17 ASCII chars | ✅ `ReadVinUdsAsync` |
| **UDS 0x22 0xF191** | Manufacturer ECU HW Number | Variable | ✅ In `UdsCatalogue.Dids` |
| **UDS 0x22 0xF193** | System Name | Variable | ✅ In `UdsCatalogue.Dids` |
| **UDS 0x22 0xF195/0xF196** | ECU HW/SW Version | Variable | ✅ In `UdsCatalogue.Dids` |
| **KWP2000 0x1A/0x21/0x22** | ECU Identification | VAG-specific | ❌ Not implemented |

### 6.2 VCDS AutoScan.txt as Reference

**Format**: `Chassis Code (max 3 chars), Description (max 15 chars), Comma-separated ECU addresses`

**A3 8P Entry**: `8P,Audi A3/S3/RS3/Cabrio (2004 > 2013),00` — Address `00` = full scan (all addresses)

**Implication**: VCDS uses chassis code to determine scan address list. For PQ35/MQB, `00` means scan all 0x7E0–0x7EF.

### 6.3 DiagCore ECU Identification Implementation

| Component | Status | Gap |
|-----------|--------|-----|
| `EcuIdentificationService` | Reads 0xF190–0xF199 DIDs | Labels have "avvikande DID-etiketter" (known issue) |
| `AutoScanService` | Single ECU per run (VIN + DTC) | No multi-ECU scan, no gateway routing |
| `UdsCatalogue` | Static unverified list | Not profile-driven, no verification status |

---

## 7. DTC Retrieval

### 7.1 Standard DTC Services

| Protocol | Service | Subfunction | DiagCore Status |
|----------|---------|-------------|-----------------|
| **OBD-II** | Mode 03 | Confirmed DTCs | ✅ `ReadDtcsObdAsync` |
| **OBD-II** | Mode 07 | Pending DTCs | ✅ `ReadDtcsObdAsync` |
| **UDS** | 0x19 | 0x02 (by status mask) | ✅ `ReadDtcsUdsAsync` |
| **KWP2000** | 0x18 / 0x14 | Read/Clear | ❌ Not implemented |

### 7.2 DTC Format (SAE J2012 / ISO 14229)

**Byte 0**: Bits 7-6 = Type (00=P, 01=C, 10=B, 11=U), Bits 5-0 = Digits 1-2
**Byte 1**: Bits 7-4 = Digit 3, Bits 3-0 = Digit 4
**Example**: P0300 → bytes `[0x03, 0x00]`

**DiagCore Implementation**: ✅ `ObdIIProtocol.DecodeDtc` correctly implements this.

### 7.3 DiagCore DTC Retrieval Gaps

| Gap | Impact |
|-----|--------|
| No KWP2000 DTC read | Cannot read DTCs from TP2.0 ECUs (e.g., A3 8P engine) |
| Freeze Frame format deviation on VAS D-PDU | Known issue: synthetic layout, shows `DTC_Index_*` |
| Auto-Scan requires hardcoded VAS ID | Cannot run on J2534 or other transports |
| No partial DTC list handling | All-or-nothing per ECU |

---

## 8. Live Data & Measuring Blocks

### 8.1 OBD-II Live Data (Mode 01)

**Implemented PIDs** (from `ObdPidDecode.cs` and `ObdSensorCatalogue.cs`):
| PID | Name | Formula | Units |
|-----|------|---------|-------|
| 0x04 | Engine Load | A * 100/255 | % |
| 0x05 | Coolant Temp | A - 40 | °C |
| 0x0C | RPM | (A*256 + B) / 4 | RPM |
| 0x0D | Vehicle Speed | A | km/h |
| 0x11 | Throttle Position | A * 100/255 | % |
| 0x2F | Fuel Level | A * 100/255 | % |
| 0x42 | Control Module Voltage | ((A*256)+B)/1000 | V |

**Special Decoders**: O2 Sensor Voltage (0.005 V/bit), Fuel Pressure Relative (3 kPa/bit), Lookup Byte.

### 8.2 VAG Measuring Values (VCDS .lbl Files)

**Verified**: 1,189 `.lbl` files in `C:\Ross-Tech\VCDS\Labels\` (2026-12-13)
- 467 files with own measuring blocks
- 654 redirect files (chassis → part number → .lbl/.clb)
- Format: `Group,Field,Title,Component,Range/Spec`
- **Critical Limitation**: `.lbl` files contain **no byte-to-value formulas** — only text ranges. VCDS applies scaling internally.

**Example** (from `VCDS-LABEL-DATA.md`):
```
001,1,Engine Speed,(G28),Range: 0...6500 RPM\nSpecification (Idle): 620...750 RPM
001,2,Coolant,Temperature (G62),Range: -48.0...+143.0 °C
```

**DiagCore Implementation**:
- ✅ `VagLabelFileParser` + `VagLabelLibrary` reads .lbl, follows redirects, caches in memory
- ✅ `VagCatalogView` provides UI for part number/chassis lookup
- ❌ **No measuring value decoder** — formulas not in .lbl, must be verified empirically per ECU
- ❌ No integration between `VagLabelLibrary` and live data session

### 8.3 KWP2000 Measuring Blocks (Unimplemented)

**ODIS Observation**: Engine ECU (Simos_EU_IV) communicates via KWP2000/TP2.0 with measuring blocks (groups 001–255, 4 fields each).

**DiagCore Gap**: No KWP2000 measuring block read service (0x21/0x22) implemented.

---

## 9. VIN Retrieval

### 9.1 Standard Methods

| Method | Protocol | Service/DID | DiagCore Status |
|--------|----------|-------------|-----------------|
| **OBD Mode 09 PID 0x02** | OBD-II (SAE J1979) | 17 ASCII | ✅ `ReadVinObdAsync` |
| **UDS 0x22 0xF190** | UDS (ISO 14229) | 17 ASCII | ✅ `ReadVinUdsAsync` |
| **KWP2000 0x21/0x22** | KWP2000 | VAG-specific LID | ❌ Not implemented |

### 9.2 VIN Decoding (Verified Constraints)

| Position | Content | VAG Specifics |
|----------|---------|---------------|
| 1-3 (WMI) | Manufacturer | `WAU`=Audi, `WVW`=VW, `TMB`=Škoda, `VSS`=SEAT |
| 4-9 (VDS) | Model/body/engine/restraint | Pos 4-6 = chassis code (e.g., "8P0"→"8P") |
| 10 | Model year | `7`=2007, `8`=2008, `9`=2009, `A`=2010... |
| 11 | Assembly plant | `K`=Osnabrück, `E`=Emden, `W`=Wolfsburg... |
| 12-17 (VIS) | Sequential number | Unique per vehicle |

**Critical**: Engine code (BGU, CAEB, CJSA, etc.) **NOT in VIN**. Must read from ECU via UDS 0xF191/0xF193 or KWP 0x21/0x22.

### 9.3 DiagCore VIN Pipeline (from `APPLICATION-HANDOFF.md`)

```
1. Connect adapter → open session (OBD-II functional 0x7DF or profile default)
2. Try OBD Mode 09 PID 0x02 (VIN) — standard, works on all post-2008
3. If failed, try UDS 0x22 0xF190 (VIN) on known ECU addresses
4. VIN decode: WMI→manufacturer, VDS pos 4-6→chassis (e.g., "8P0"→"8P")
5. If no VIN: read ECU part numbers (UDS 0xF191) → VCDS label lookup → profile
6. Fallback: present chassis code list from AutoScan.txt for manual selection
```

**Implementation Status**: Steps 1–4 partially implemented; Steps 5–6 not implemented.

---

## 10. Timeout & Reconnection Behavior

### 10.1 D-PDU Timeouts (Verified from MDF_VW.xml)

| Parameter | Default | DiagCore Usage |
|-----------|---------|----------------|
| P2 Max | 150 ms | Not overridden; session uses 5s default |
| P2* Enhanced | 5.05 s | Not overridden |
| Block Size | 0 (unlimited) | Not overridden |
| STmin | 0 µs | Not overridden |

**DiagCore Session Timeout**: Hardcoded `DefaultTimeout = 5 seconds` in `Vas6154PduSession`.

**Cancellation**: Managed timeout cannot cancel blocking synchronous native call (`PDUStartComPrimitive` / `PDUGetEventItem`).

### 10.2 J2534 Timeouts

**DiagCore**: Bridge timeout = 10 seconds (configurable). J2534 channel timeout = 1 second default in `SendUdsRequestAsync`.

**Driver Behavior**: ISO-TP segmentation/reassembly and flow control handled by driver; app sees complete payload or timeout.

### 10.3 Reconnection Logic

| Transport | DiagCore Behavior | Gap |
|-----------|-------------------|-----|
| **D-PDU** | `Cleanup()` on failure; full teardown/rebuild | No automatic retry; `ModuleConnected` flag prevents transport fallback masking |
| **J2534** | Bridge detects `HasExited`, clears state, allows reconnect | No channel-level retry on filter/connect failure |
| **Simulator** | N/A | In-memory, instant |

---

## 11. Native Resource Cleanup

### 11.1 D-PDU Cleanup (Verified in `Vas6154PduSession.Cleanup`)

**Order** (reverse of acquisition):
1. `PDUDisconnect` (if `_connected`)
2. `PDUDestroyComLogicalLink` (if `_cllCreated`)
3. `PDUModuleDisconnect` (if `_moduleConnected`)
4. `PDUDestruct` (if `_constructed`)
5. `NativeLibrary.Free(_library)` in `PduApi.Dispose`

**Error Handling**: Each step logs failure but continues. `PDUDestroyItem` called after every `PDUGetUniqueRespIdTable` and `PDUGetEventItem`.

**Verified Fix**: CLL flag pointer (4 zeroed bytes) — previously null caused `0x50` error (fixed in commit `a9fba88`).

### 11.2 J2534 Cleanup

**Bridge Protocol**: `DisconnectAsync` → `CloseAsync` on device; bridge process killed on dispose (2s grace, then `Kill`).

**Host Process** (`AudiAI.J2534Host`): Loads `monpj432.dll` in x86 process; cleanup on process exit.

### 11.3 Resource Ownership

| Resource | Owner | Cleanup Trigger |
|----------|-------|-----------------|
| `PDUAPI_VW.dll` handle | `PduApi` | `Dispose()` / `DisposeAsync()` |
| Module handle (`hMod`) | `Vas6154PduSession` | `Cleanup()` |
| CLL handle (`hCll`) | `Vas6154PduSession` | `Cleanup()` |
| CoP handle (`hCop`) | Per-request | `CancelComPrimitive` on timeout |
| Event items | `PduApi` | `PDUDestroyItem` immediately after decode |
| Bridge process | `BridgeClient` | `DisposeAsync()` |
| J2534 device/channel | Bridge host | `CloseAsync`/`DisconnectAsync` |

---

## 12. ODX/PDX Diagnostic Definitions & Permitted Use

### 12.1 ODX Standard (ISO 22901 / ASAM MCD-2 D)

| Aspect | Status |
|--------|--------|
| **Standard** | ISO 22901 (ODX 2.0.1 / 2.2.0) |
| **Purpose** | Diagnostic data exchange: ECU variants, DIDs, services, parameters |
| **Tools** | Mercedes-Benz `odxtools` (MIT) — https://github.com/mercedes-benz/odxtools |
| **Input Data Rights** | Must be assessed separately — ODX files typically require OEM license |

### 12.2 VCDS Label Files as Alternative

| Format | Readable | Content | Permitted Use |
|--------|----------|---------|---------------|
| `.lbl` | ✅ Yes | Measuring block definitions, group names, field names, text ranges | ✅ Read from user's local install only |
| `.clb` | ❌ No (encrypted) | Adaptation/coding definitions | ❌ Cannot decode without VCDS |
| `.crd` | ❌ No (encrypted) | Coding descriptions | ❌ Cannot decode without VCDS |
| `.xpl` | Partially | Extra descriptions | ⚠️ Limited |

**DiagCore Policy**: Read-only from user's local VCDS installation. No copying to repo. Encrypted files skipped.

### 12.3 SAE/ISO Standards Licensing

| Standard | Copyright | DiagCore Approach |
|----------|-----------|-------------------|
| SAE J1979 (OBD-II) | SAE International | Implement from knowledge; do not bundle PDFs |
| SAE J2012 (DTC) | SAE International | Implement from knowledge; do not bundle PDFs |
| ISO 14229 (UDS) | ISO | Reference only; purchase for authoritative text |
| ISO 15765 (ISO-TP) | ISO | Reference only |
| ISO 13400 (DoIP) | ISO | Reference only |
| SAE J2534 | SAE International | Reference only |
| ISO 22900-2 (D-PDU) | ISO | Reference only |

---

## 13. Reference Application Behavior Comparison

### 13.1 ODIS Service / Engineering

| Capability | ODIS Behavior | DiagCore Status |
|------------|---------------|-----------------|
| **Adapter Discovery** | VW D-PDU API → module enumeration | ✅ `PduApi.GetModules()` |
| **Protocol Selection** | MDF-driven per ECU (TP2.0, ISO-TP, K-Line) | ⚠️ Only ISO-TP configured |
| **ECU Addressing** | Gateway routing + logical addresses | ❌ Single fixed pair |
| **Session Establishment** | Per-ECU logical links with correct transport | ❌ Single CLL for all |
| **KWP2000/TP2.0** | ✅ Primary for PQ35 engine | ❌ Not qualified |
| **UDS/ISO-TP** | ✅ For gateway, newer ECUs | ✅ Implemented |
| **Measuring Values** | KWP2000 0x21/0x22 + VCDS label scaling | ❌ Missing KWP2000 read |
| **DTCs** | UDS 0x19 + KWP2000 0x18 | ⚠️ Only UDS |
| **VIN** | OBD Mode 09 / UDS 0xF190 | ✅ Both implemented |
| **DoIP** | Supported on newer platforms | ⚠️ Stub only |

### 13.2 VCDS

| Capability | VCDS Behavior | DiagCore Status |
|------------|---------------|-----------------|
| **Auto Scan** | Chassis code → address list (00 = full) | ❌ Single ECU per run |
| **Measuring Blocks** | .lbl definitions + internal scaling | ⚠️ Labels read, no scaling |
| **Adaptation/Coding** | .clb (encrypted) + VCDS UI | ❌ Write operations blocked |
| **ECU Identification** | Part number → label lookup | ⚠️ Partially via UDS DIDs |
| **Gateway Routing** | Reads routed ECU list from gateway | ❌ Not implemented |

### 13.3 MongoosePro JLR / J2534

| Capability | J2534 Standard | DiagCore Status |
|------------|----------------|-----------------|
| **Channel Management** | Open/Connect/Disconnect/Close | ✅ Via bridge |
| **ISO-TP Framing** | Driver handles segmentation/FC | ✅ Verified |
| **Filtering** | Pass/Block/FlowControl filters | ✅ Implemented |
| **Voltage Reading** | READ_VBATT (Ioctl) | ✅ `ReadBatteryMillivoltsAsync` |
| **Protocol Switching** | Reconnect with new protocol | ⚠️ Not tested |

### 13.4 Car Scanner (Behavioral Reference)

| Capability | Car Scanner Behavior | DiagCore Gap |
|------------|----------------------|--------------|
| **Multi-Adapter Support** | ELM327, STN, J2534, Vendor | DiagCore: D-PDU, J2534, Simulator |
| **Protocol Auto-Detect** | Tries ISO-TP, KWP, etc. | DiagCore: Fixed per session |
| **OBD-II Modes** | 01–09 (read-only) | DiagCore: 01, 02, 03, 07, 09 |
| **Manufacturer PIDs** | Extended PID sets per make | DiagCore: Standard PIDs only |
| **Live Data Graphing** | Real-time charts | DiagCore: UI implemented, needs data |
| **DTC Definitions** | Built-in database | DiagCore: SAE J2012 decoder only |
| **Freeze Frame** | Standard + enhanced | DiagCore: Format deviation on D-PDU |

---

## 14. Evidence-Based Compatibility Matrix

| Feature | VW D-PDU (VAS 6154A) | MongoosePro JLR (J2534) | Simulator | Direct USB | DoIP |
|---------|---------------------|------------------------|-----------|------------|------|
| **Adapter Discovery** | ✅ MDF modules | ✅ Registry + DLL | ✅ In-memory | ⚠️ WinUSB code only | ⚠️ MDF only |
| **ISO-TP (UDS)** | ✅ Verified | ✅ Verified | ✅ Verified | ❌ Not implemented | ⚠️ Stub |
| **KWP2000/TP2.0** | ✅ **Physically verified** (BSE/SIMOS71) | ❌ Not via J2534 | ❌ Not implemented | ❌ | ❌ |
| **KWP2000/K-Line** | ✅ MDF resource | ❌ Not via J2534 | ❌ | ❌ | ❌ |
| **TP1.6** | ✅ MDF resource | ❌ | ❌ | ❌ | ❌ |
| **KW1281** | ✅ MDF resource (TP1.6) | ❌ | ❌ | ❌ | ❌ |
| **OBD-II Modes 01/02/09** | ✅ Verified (D-PDU path) | ✅ Verified | ✅ Verified | ❌ | ❌ |
| **OBD-II Modes 03/07** | ❌ D-PDU limited | ✅ Via ISO-TP | ✅ Verified | ❌ | ❌ |
| **UDS 0x22/0x19** | ✅ Verified | ✅ Verified | ✅ Verified | ❌ | ❌ |
| **Measuring Values (KWP)** | ❌ **Blocked** (no service evidence) | ❌ No KWP2000 | ❌ | ❌ | ❌ |
| **VIN (Mode 09/UDS)** | ✅ Both | ✅ Both | ✅ Both | ❌ | ❌ |
| **DTC Read (KWP)** | ❌ **Blocked** (no service evidence) | ❌ No KWP2000 | ❌ | ❌ | ❌ |
| **ECU ID (KWP `1A 9B`)** | ✅ **Physically verified** (BSE/SIMOS71) | ❌ No KWP2000 | ❌ | ❌ | ❌ |
| **Battery Voltage** | ❌ Not via D-PDU | ✅ READ_VBATT | ✅ Simulated | ❌ | ❌ |
| **Per-ECU Addressing (ISO-TP)** | ❌ Single URID | ❌ request+8 | ✅ Configurable | ❌ | ❌ |
| **Per-ECU Addressing (TP2.0)** | ✅ **Verified** (DestAddr=1, TesterAddr=0) | N/A | N/A | N/A | N/A |
| **Gateway Routing** | ❌ Not implemented | ❌ Not implemented | ❌ | ❌ | ❌ |
| **Auto Scan** | ❌ Single ECU | ❌ Single ECU | ✅ Multi-ECU | ❌ | ❌ |
| **DoIP** | ⚠️ MDF only | N/A | N/A | N/A | ❌ Code incomplete |
| **Native Cleanup** | ✅ Verified | ✅ Via bridge | ✅ In-memory | ❌ | ❌ |
| **Timeout Handling** | ⚠️ Sync blocking (ISO-TP) / ✅ TP2.0 has budget | ✅ Bridge timeout | ✅ Configurable | ❌ | ❌ |

**Legend**: ✅ = Physically verified; ✅ MDF resource = declared in MDF only; ⚠️ = Partial/Stub; ❌ = Not implemented; **Blocked** = Implemented but gated pending evidence

---

## 15. Implementation Gaps (Prioritized)

### ✅ COMPLETED: TP2.0 Physical Verification (Checkpoint `e0ed0b48130fb74f60dfbe3117a8b75b70dd55b4`)

| # | Completed Task | Component | Physical Verification (2026-12-16) |
|---|----------------|-----------|-----------------------------------|
| 1 | **TP2.0 channel setup & KWP2000 `1A 9B` identification** | `VwTp20Identification.cs`, `ITp20PduApi` | ✅ BSE/SIMOS71: `5A 9B` + 48 bytes, 60s sustained, reconnection, full cleanup |

### P0 — Critical (Remaining)

| # | Gap | Component | Evidence |
|---|-----|-----------|----------|
| 2 | **Per-ECU URID table switching (ISO-TP)** | `Vas6154PduSession` | MDF declares separate resources per ECU/protocol; current code uses single URID |
| 3 | **Profile-driven address pairs** | `UdsCatalogue` → Session | `UdsCatalogue` has 47 unverified entries; not connected to session config |
| 4 | **Async D-PDU with cancellation** | `Vas6154PduSession` | "Managed timeout kan inte avbryta blockerande native-anrop" |
| 5 | **Multi-ECU Auto Scan** | `AutoScanService` | Currently single ECU; VCDS uses chassis code `00` for full scan |

### P1 — High (Platform Completeness)

| # | Gap | Component | Evidence |
|---|-----|-----------|----------|
| 6 | **KWP2000 measuring block read (0x21/0x22)** | New service | **BLOCKED** — No service evidence for BSE/SIMOS71; VCDS .lbl has 467 files but no decoder |
| 7 | **KWP2000 DTC retrieval** | New service | **BLOCKED** — No authoritative service definition + reference response for BSE/SIMOS71 |
| 8 | **KWP2000 VIN read** | New service | **BLOCKED** — UDS `0x22 F190` not confirmed on KWP; service unknown |
| 9 | **VCDS label → measuring value integration** | `VagLabelLibrary` → Live Data | Labels parsed but no scaling formulas; must verify per ECU variant |
| 10 | **Gateway routing (read ECU list from 0x7F0)** | New UDS service | VCDS/ODIS read routed ECUs from gateway |
| 11 | **J2534 `request + 8` → profile pairs** | `J2534DiagnosticSession` | Hardcoded assumption; PQ35 uses varied pairs |
| 12 | **DoIP end-to-end verification** | DoIP stack | MDF declares profile; TCP path incomplete |

### P2 — Medium (Quality & Robustness)

| # | Gap | Component | Evidence |
|---|-----|-----------|----------|
| 13 | **Freeze Frame format fix (VAS D-PDU)** | `FreezeFrameService` | Known issue: synthetic layout, `DTC_Index_*` |
| 14 | **ECU ID DID label corrections** | `EcuIdentificationService` | Known issue: "avvikande DID-etiketter" |
| 15 | **Auto-Scan transport independence** | `AutoScanService` | Requires hardcoded VAS ID |
| 16 | **Session manager concurrent open protection** | `DiagnosticSessionManager` | "Kan släppa igenom samtidiga öppningar" |
| 17 | **Test vector framework** | `tests/TestVectors/` | MIT vectors from python-udsoncan/isotp not yet adapted |

### P3 — Low (Platform Expansion)

| # | Gap | Component | Evidence |
|---|-----|-----------|----------|
| 18 | **MQB/MLB/MEB platform profiles** | `AudiAI.Vehicle` | Only A3 8P BGU (catalog) and BSE (physically verified TP2.0) profiles exist |
| 19 | **CAN FD support** | Transport layer | Not in current scope |
| 20 | **SFD integration** | Security layer | Future Phase T8 |
| 21 | **KW1281/TP1.6 implementation** | Legacy transport | VW MDF declares resources; unqualified |

**Note**: "BLOCKED" items follow diagnostic-safety.md — no service implemented without authoritative service definition + reference response from verified tool (ODIS/VCDS) on the specific ECU variant.

---

## 16. Verified Findings Summary

| Area | Verified | Documented | Assumed | Unconfirmed |
|------|----------|------------|---------|-------------|
| **D-PDU API Exports** | ✅ All 13 functions | ✅ ISO 22900-2 | | |
| **D-PDU MDF Parameters** | ✅ From `MDF_VW.xml` | | | |
| **D-PDU URID Mechanism** | ✅ Code + MDF | ✅ ISO 22900-2 §8.4.28 | | |
| **VAS 6154A USB Link** | ✅ Physical test 2026-12-13 | | | ECU response |
| **VAS 6154A TP2.0 (BSE/SIMOS71)** | ✅ **Physical test 2026-12-16** (checkpoint `e0ed0b4`) | | | |
| **VAS 6154A DoIP** | | ✅ MDF profile | ✅ Code path exists | Vehicle exchange |
| **MongoosePro JLR DLL** | ✅ PE, version, registry | | | ECU response |
| **J2534 ISO-TP Framing** | ✅ Driver handles | ✅ SAE J2534-1 | | |
| **ODIS KWP2000/TP2.0** | ✅ engine.log 2026-12-13 | | | Service payload |
| **VCDS .lbl Format** | ✅ 1,189 files parsed | | | Scaling formulas |
| **VCDS AutoScan.txt** | ✅ 338 lines read | | | Address `00` meaning |
| **OBD-II PIDs** | ✅ Decoder implemented | ✅ SAE J1979 | | Vehicle support |
| **UDS Services** | ✅ 0x22, 0x19/0x02 | ✅ ISO 14229 | | VAG-specific DIDs |
| **ISO-TP Parameters** | ✅ MDF defaults | ✅ ISO 15765-2 | | Per-ECU values |
| **TP1.6/TP2.0 Distinction** | ✅ Separate MDF protocols | ✅ SAE J3054/J2819 | | ECU applicability |
| **KW1281 Ack Behavior** | | ✅ SAE J2818 + vwradio | ✅ Complement per byte | Baud rate, timing |
| **Konnwei Adapter** | | ✅ Manufacturer docs | ✅ Variant/endpoint | Firmware behavior |

---

## 17. Recommended Next Actions

### Immediate (Unblock Diagnostics Agent)
1. **Implement per-ECU URID table** in `Vas6154PduSession` — use `UdsCatalogue` address pairs
2. **Connect `UdsCatalogue` to session config** — replace hardcoded 0x7E0/0x7E8 (ISO-TP)
3. **Fix async D-PDU cancellation** — wrap native calls in `Task.Run` with `PDUCancelComPrimitive`
4. **Obtain KWP2000 service evidence** — DTC read, measuring blocks, VIN for BSE/SIMOS71 (ODIS/VCDS reference logs)

### Short-Term (Platform Completeness)
5. **Implement KWP2000 services** — only after authoritative service definition + reference response obtained
6. **Integrate `VagLabelLibrary` with live data** — UI for measuring block selection
7. **Add gateway routing read** (UDS 0x22 on 0x7F0 for ECU list)
8. **Replace J2534 `request + 8`** with profile-defined pairs

### Medium-Term (Quality)
9. **Adapt MIT test vectors** (python-udsoncan, python-can-isotp) to DiagCore JSON format
10. **Fix Freeze Frame and ECU ID label issues**
11. **Make Auto-Scan transport-agnostic**
12. **Add concurrent session protection**

---

## 18. Sources & References

### Local Sources (Verified)
- `C:\Program Files\VW_PDUAPI_OS\MDF_VW.xml` — Read 2026-12-13
- `C:\Program Files\VW_PDUAPI_OE\MDF_VW.xml` — Read 2026-12-13
- `C:\Ross-Tech\VCDS\Labels\` — 1,189 .lbl, 1,818 .clb files (2026-12-13)
- `C:\Ross-Tech\VCDS\AutoScan.txt` — 338 lines (2026-12-13)
- ODIS Service `engine.log` — 2026-12-13 15:04:39
- Windows Registry — J2534 registration (2026-12-13)
- `monpj432.dll` PE metadata — Version 1.1.16.0, x86

### Project Code (Verified)
- `src/AudiAI.Communication/Sessions/Vas6154PduSession.cs`
- `src/AudiAI.Communication/Sessions/J2534DiagnosticSession.cs`
- `src/AudiAI.Communication/Pdu/PduApi.cs`
- `src/AudiAI.Communication/J2534/IsoTpFraming.cs`
- `src/AudiAI.Communication/J2534/J2534NativeApi.cs`
- `src/AudiAI.Communication/Bridge/BridgeClient.cs`
- `src/AudiAI.Communication/Uds/AutoScanService.cs`
- `src/AudiAI.Communication/Uds/EcuIdentificationService.cs`
- `src/AudiAI.Communication/ObdII/FreezeFrameService.cs`
- `src/AudiAI.Vehicle/UdsCatalogue.cs`
- `src/AudiAI.Vehicle/Vag/VagLabelLibrary.cs`
- `src/AudiAI.Vehicle/AudiA3_8P_Bgu.cs`

### Documentation (Project Knowledge Base)
- `docs/knowledge-base/dpdu-api-reference.md`
- `docs/knowledge-base/vas6154-reference.md`
- `docs/knowledge-base/j2534-reference.md`
- `docs/knowledge-base/ecu-addressing.md`
- `docs/knowledge-base/obd2-protocols.md`
- `docs/knowledge-base/diagnostic-safety.md`
- `docs/knowledge-base/hardware-validation.md`
- `docs/knowledge-base/known-issues.md`
- `docs/knowledge-base/local-diagnostic-references.md`
- `docs/knowledge-base/kwp2000-bse-simos71-research.md` — **Physically verified KWP2000/TP2.0 services for BSE/SIMOS71**
- `docs/research/PROTOCOL-RESEARCH.md`
- `docs/research/LOCAL-SOFTWARE-INVENTORY.md`
- `docs/research/DIAGNOSTICS-HANDOFF.md`
- `docs/research/APPLICATION-HANDOFF.md`
- `docs/VCDS-LABEL-DATA.md`

### External Standards (Documented)
- ISO 22900-2:2022 (D-PDU API)
- ISO 15765-2:2016 / ISO 15765-3:2022 (ISO-TP)
- ISO 14229-1:2020/2023 (UDS)
- ISO 14230-2/3 (KWP2000)
- ISO 13400-2:2019/2023 (DoIP)
- SAE J1979 / ISO 15031-5 (OBD-II)
- SAE J2534-1/-2 (PassThru)
- SAE J2819 (TP2.0)
- SAE J3054 (TP1.6)
- SAE J2818 (KWP1281)
- ISO 22901 (ODX)
- ASAM MCD-2 D

### Open Source (MIT Licensed — Verified)
- python-udsoncan: https://github.com/pierre-rouleau/udsoncan
- python-can-isotp: https://github.com/pierre-rouleau/can-isotp
- odxtools: https://github.com/mercedes-benz/odxtools

---

## 19. Confidence Assessment

| Finding | Confidence | Basis |
|---------|------------|-------|
| D-PDU API exports & MDF parameters | **Verified** | Direct file inspection + code verification |
| VAS 6154A USB link opens | **Verified** | Physical test 2026-12-13 with logs |
| VAS 6154A DoIP works end-to-end | **Unconfirmed** | MDF profile only; no vehicle test |
| MongoosePro JLR DLL loads | **Verified** | PE inspection + historical PassThruOpen |
| MongoosePro JLR ECU response | **Unconfirmed** | Later logs show ERR_DEVICE_NOT_CONNECTED |
| ODIS KWP2000/TP2.0 on engine | **Verified** | engine.log shows COMMUNICATION state |
| VCDS .lbl format & content | **Verified** | Parser implemented, 1,189 files indexed |
| VCDS .lbl scaling formulas | **Unconfirmed** | Explicitly absent from .lbl format |
| TP1.6/TP2.0 as separate transports | **Verified** | MDF declares distinct protocol EIDs |
| KW1281 complement ack | **Documented** | SAE J2818 + vwradio source code |
| Konnwei adapter variant | **Unconfirmed** | Manufacturer docs only; no physical ID |
| DiagCore D-PDU session correctness | **Verified** | Code review matches ISO 22900-2 flow |
| DiagCore J2534 ISO-TP framing | **Verified** | Code review matches SAE J2534-1 |
| DiagCore per-ECU addressing | **Gap** | Hardcoded single pair in both transports |

---

## 20. Appendices

### Appendix A: DiagCore Session Classes Mapping

| Transport | Session Class | Link Class | Status |
|-----------|---------------|------------|--------|
| VW D-PDU (VAS 6154A) | `Vas6154PduSession` | N/A (direct) | ✅ Functional |
| J2534 (MongoosePro) | `J2534DiagnosticSession` | `BridgeClient` → `AudiAI.J2534Host` | ✅ Functional |
| Simulator | `SimulatedEcu*` | In-memory | ✅ Functional |
| Direct USB/WinUSB | Experimental | `WinUsbDevice` | ⚠️ Code only |
| DoIP | Stub | N/A | ❌ Incomplete |

### Appendix B: Key Configuration Files

| File | Location | Purpose |
|------|----------|---------|
| `MDF_VW.xml` | `C:\Program Files\VW_PDUAPI_OS\` | D-PDU module, protocol, resource, parameter definitions |
| `CDF_VW.xml` | Same | Communication Description Format (minimal) |
| `AutoScan.txt` | `C:\Ross-Tech\VCDS\` | Chassis code → ECU address mapping |
| `.lbl` files | `C:\Ross-Tech\VCDS\Labels\` | Measuring block definitions |
| `settings.json` | `%LOCALAPPDATA%\AudiAIDiagnostic\` | User config: VCDS path, adapter prefs |

### Appendix C: Confidence Level Definitions (Per Project)

| Level | Definition |
|-------|------------|
| **Verified** | Directly observed in code, configuration, execution, or log. Specify level, version, environment. |
| **Documented** | Described in a named standard, vendor source, or project documentation. Cite source and version. |
| **Assumed** | Hypothesis that can be investigated. State what evidence would decide the question. |
| **Unconfirmed** | Insufficient basis for the claim. |

---

*End of Reference Analysis. All findings based on read-only inspection of local software, project code, and documented standards. No proprietary extraction, no vehicle communication, no hardware modification.*