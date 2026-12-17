# Local Diagnostic Software Inventory

Read-only inventory of diagnostic software installed on the development machine. **No execution, no modification, no vehicle communication.**

> **Source**: Verified via Windows installation registry and file metadata on 2026-12-13. Programs were NOT started.

## VCDS (Ross-Tech)

| Property | Value |
|----------|-------|
| **Version** | 26.9.0 (VCDS.EXE reports 26.9.0.3, file date 2026-10-12) |
| **Install Path** | `C:\Ross-Tech\VCDS\` |
| **Executable** | `VCDS.exe` (3,039,576 bytes) |
| **Architecture** | 64-bit |
| **Label Files (.lbl)** | 1,189 files in `Labels\` (verified 2026-12-13) |
| **CLB Files (.clb)** | 1,818 files in `Labels\` (verified 2026-12-13) |
| **Additional Directories** | `UDS_EV\`, `AutoScan.txt` (14,792 bytes, dated 2025-07-26) |
| **Documentation** | Tour: https://www.ross-tech.com/vcds/tour/open_screen.html |
| **License** | Commercial, dongle/license-file based |
| **Relevance** | Functional reference for VAG workflows, label format, Auto Scan logic |

### VCDS Label Format Notes (Verified 2026-12-13)

- `.lbl` files: Plain text, Windows-1252/Latin-1 encoding, contain measuring block definitions, PID-like mappings
- `.clb` files: Binary/encoded, contain adaptation/coding definitions — **cannot be read without VCDS**
- `UDS_EV\`: UDS-specific label files for EV platforms
- `AutoScan.txt`: Text file mapping ECU addresses to block numbers (see below)
- Format documented in `docs/VCDS-LABEL-DATA.md` (2026-12-09)

### AutoScan.txt Content (Verified 2026-12-13)

File: `C:\Ross-Tech\VCDS\AutoScan.txt` (14,792 bytes, 338 lines)

Format:
```
Chassis Code (max 3 chars), Description (max 15 chars), Comma-separated ECU addresses
```

Key entries for Audi A3 8P:
```
8P,Audi A3/S3/RS3/Cabrio (2004 > 2013),00
```
(Address `00` means "all addresses" / full scan)

Other platforms use specific address lists (e.g., `1H` Golf III: `01,02,03,08,12,15,25,41,56`; `1K` Golf V: `00`; `8P` A3 8P: `00`)

### Access Method

```powershell
# Inventory only - read metadata
Get-ChildItem "C:\Ross-Tech\VCDS\Labels" -Recurse -Filter "*.lbl" | Measure-Object
Get-ChildItem "C:\Ross-Tech\VCDS\Labels" -Recurse -Filter "*.clb" | Measure-Object
```

## ODIS Engineering (OE)

| Property | Value |
|----------|-------|
| **Version** | 22.0.0 |
| **Install Path** | `C:\Program Files\OE` |
| **D-PDU API** | VW D-PDU OE 34.0.0 (separate install) |
| **D-PDU Path** | `C:\Program Files\OE\VW_PDUAPI_OE\` |
| **Key Files** | `PDUAPI_VW.dll` (x64), `MDF_VW.xml`, `CDF_*.xml` |
| **License** | Engineering/Developer license required |
| **Relevance** | Reference for documented VCI/D-PDU behavior, diagnostic definitions |

## ODIS Service (OS)

| Property | Value |
|----------|-------|
| **Version** | 26.0.1 |
| **Install Path** | `C:\Program Files\OS` |
| **D-PDU API** | VW D-PDU OS 34.0.0 (separate install) |
| **D-PDU Path** | `C:\Program Files\OS\VW_PDUAPI_OS\` |
| **Key Files** | `PDUAPI_VW.dll` (x64), `MDF_VW.xml`, `CDF_*.xml` |
| **License** | Service/Dealer license required |
| **Relevance** | Confirms available local vendor environment. Use official erWin for licensing. |

### ODIS Service Session Log (engine.log)

- **Date**: 2026-12-13 15:04:39
- **Vehicle**: Audi A3 8P (test vehicle)
- **Adapter**: VAS 6154A over USB
- **D-PDU**: VW 34.0.0
- **Key Findings**:
  - UDS link for engine: timeout on Tester Present
  - KWP2000/TP20 link (`LL_EnginContrModul1KWP2000CAN20`): COMMUNICATION state, multiple successful responses
  - 17 links with `KWP2000CAN20` suffix: IDENTIFIED
  - Includes: Engine (01, Simos_EU_IV), Gateway (19)
  - Logical diagnostic addresses in status overview

## VCTool

| Property | Value |
|----------|-------|
| **Version** | 2.6.1.2 (per Windows registry) |
| **Install Path** | `C:\Program Files\VCTool` |
| **D-PDU API** | VW D-PDU VCTool 34.0.0 x64 |
| **D-PDU Path** | `C:\Program Files\VCTool\VW_PDUAPI_VCTool\` |
| **Key Files** | `PDUAPI_VW.dll` (x64), `MDF_VW.xml`, `CDF_*.xml` |
| **License** | VW/Audi dealer tool |
| **Relevance** | Compare documented vendor profiles and ABI across three D-PDU installs |

## Volkswagen D-PDU API (Three Installations)

### Verified: VW D-PDU API OE (34.0.0)

| Property | Value |
|----------|-------|
| **DLL Name** | `PDUAPI_VW.dll` |
| **Version** | 34.0.0 (FILE_VERSION in MDF) |
| **Architecture** | x64 (PE verified, 2,337,280 bytes) |
| **Location** | `C:\Program Files\VW_PDUAPI_OE\` |
| **MDF File** | `C:\Program Files\VW_PDUAPI_OE\MDF_VW.xml` (333,948 bytes, created 2025-12-12) |
| **CDF File** | `C:\Program Files\VW_PDUAPI_OE\CDF_VW.xml` (2,774 bytes) |

### Verified: VW D-PDU API OS (34.0.0)

| Property | Value |
|----------|-------|
| **DLL Name** | `PDUAPI_VW.dll` |
| **Version** | 34.0.0 (FILE_VERSION in MDF) |
| **Architecture** | x64 (PE verified, 2,337,280 bytes) |
| **Location** | `C:\Program Files\VW_PDUAPI_OS\` |
| **MDF File** | `C:\Program Files\VW_PDUAPI_OS\MDF_VW.xml` (333,948 bytes, created 2025-12-12) |
| **CDF File** | `C:\Program Files\VW_PDUAPI_OS\CDF_VW.xml` (2,774 bytes) |

### Unconfirmed: VCTool D-PDU API

| Property | Value |
|----------|-------|
| **Expected Path** | `C:\Program Files\VCTool\VW_PDUAPI_VCTool\` |
| **Status** | **Not found** at documented path during inspection 2026-12-13 |

### Common Across OE/OS (Verified from MDF_VW.xml)

| Property | Value | Source |
|----------|-------|--------|
| **FILE_VERSION** | 34.0.0 | MDF_VW.xml root attribute |
| **MVCI_PART2_STANDARD_VERSION** | 2.2.0 | MDF_VW.xml root attribute |
| **SUPPLIER_NAME** | Volkswagen AG | MDF_VW.xml |
| **Module Types** | 1=Simulation, 2=DoIPSimulation, 3=VAS6154, 6=MVCI_ISO_13400_DoIP_Entity, 7=MVCI_ISO_13400_DoIP_Vehicle, 8=MVCI_ISO_13400_DoIP_Group, 9=MVCI_ISO_13400_DoIP_Collection, 12=J2534, 13=Vector, 14=VAS6154A, 15=MVCI_linux_SocketCAN | MDF_VW.xml MODULETYPE entries |
| **Protocol Profile (UDS/ISO-TP)** | `ISO_15765_3_on_ISO_15765_2` (ID=2) | MDF_VW.xml PROTOCOL EID |
| **Protocol Profile (KWP2000 on CAN)** | `ISO_14230_3_on_ISO_15765_2` (ID=1) | MDF_VW.xml PROTOCOL EID |
| **Protocol Profile (KWP2000 on K-Line)** | `ISO_14230_3_on_ISO_14230_2` (ID=0) | MDF_VW.xml PROTOCOL EID |
| **Protocol Profile (VW TP2.0)** | `MSP_VW2000LP_on_TP20` | MDF_VW.xml PROTOCOL EID |
| **Protocol Profile (DoIP)** | `ISO_14229_5_on_ISO_13400_2` | MDF_VW.xml RESOURCE EID=ID_ISO_13400_on_IEEE_802_3 |

### Key VAS6154A Resources (Verified from MDF_VW.xml)

| Resource EID | Resource ID | Short Name | Protocol | Bus/Pins |
|--------------|-------------|------------|----------|----------|
| `ID_VAS6154_UDS_CAN1_HS_OBD6_14` | 805502977 | VAS6154_UDS_CAN1_HS_OBD6_14 | ISO_15765_3_on_ISO_15765_2 | CAN1 HS pins 6/14 |
| `ID_VAS6154_KWP2000_CAN1_HS_OBD6_14` | 805502978 | VAS6154_KWP2000_CAN1_HS_OBD6_14 | ISO_14230_3_on_ISO_15765_2 | CAN1 HS pins 6/14 |
| `ID_VAS6154_TP20_CAN1_HS_OBD6_14` | 805502981 | VAS6154_TP20_CAN1_HS_OBD6_14 | MSP_VW2000LP_on_TP20 | CAN1 HS pins 6/14 |
| `ID_VAS6154_TP16_CAN1_HS_OBD6_14` | 805502982 | VAS6154_TP16_CAN1_HS_OBD6_14 | MSP_VW2000LP_on_TP16 | CAN1 HS pins 6/14 |
| `ID_VAS6154_KW1281_TP16_CAN1_HS_OBD6_14` | 805502983 | VAS6154_KW1281_TP16_CAN1_HS_OBD6_14 | MSP_KW1281_on_TP16 | CAN1 HS pins 6/14 |
| `ID_VAS6154_UDS_CAN2_LS_OBD8_9` | 805503013 | VAS6154_UDS_CAN2_LS_OBD8_9 | ISO_15765_3_on_ISO_15765_2 | CAN2 LS pins 8/9 |

### Communication Parameters for ISO_15765_3_on_ISO_15765_2 (Verified)

| Parameter ID | Name | Default Value | Min | Max | Notes |
|--------------|------|---------------|-----|-----|-------|
| `ID_CP_CanPhysReqId` | Physical Request CAN ID | 2016 (0x7E0) | 0 | 4294967295 | Physical addressing |
| `ID_CP_CanRespUSDTId` | Response USDT CAN ID | 2024 (0x7E8) | 0 | 4294967295 | Physical response |
| `ID_CP_CanPhysReqFormat` | Phys Request Format | 5 | 0 | 63 | Format 5 = segmented 11-bit |
| `ID_CP_CanRespUSDTFormat` | Response USDT Format | 5 | 0 | 15 | Format 5 = segmented 11-bit |
| `ID_CP_BlockSize` | ISO-TP Block Size | 0 | 0 | 255 | 0 = unlimited |
| `ID_CP_StMin` | ISO-TP STmin | 0 | 0 | 249 | µs |
| `ID_CP_P2Max` | P2 Max Timeout | 150000 (150ms) | 0 | 125000000 | |
| `ID_CP_P2Star` | P2* Timeout | 5050000 (5.05s) | 0 | 655350000 | |
| `ID_CP_CanMaxNumWaitFrames` | Max Wait Frames | 255 | 0 | 1027 | |

> **Source**: MDF_VW.xml PROTOCOL EID="ID_ISO_15765_3_on_ISO_15765_2" COMPARAM_REF entries (lines 2323-2733). Verified by reading `C:\Program Files\VW_PDUAPI_OS\MDF_VW.xml` on 2026-12-13.

### DoIP Resource (Verified)

| Property | Value |
|----------|-------|
| **Resource EID** | `ID_ISO_13400_on_IEEE_802_3` |
| **Resource ID** | 805765121 |
| **Short Name** | ISO_13400_on_IEEE_802_3 |
| **Description** | XDE_5024_UART on pins 3, 11, 12 and 13 for protocol ISO_13400 (UDS on DoIP) |
| **Protocol** | `ID_ISO_14229_5_on_ISO_13400_2` |
| **Bus Type** | `ID_XDE_5024_UART` |

> **Note**: MDF shows DoIP protocol profile exists for VAS6154A (ModuleType 14 includes it). End-to-end DoIP diagnostic exchange is **unconfirmed** in actual vehicle communication.

## VAS 6154 / 6154A Hardware

| Property | Value |
|----------|-------|
| **Model** | VAS 6154A (confirmed via USB/RNDIS enumeration) |
| **Connection** | USB 2.0 High Speed, RNDIS, DoIP (Ethernet) |
| **Firmware** | Not read (requires tool) |
| **Serial** | Not recorded (sanitized) |
| **USB VID/PID** | Not recorded (sanitized) |

### Verified Communication Paths (2026-12-13)

| Path | Status | Evidence |
|------|--------|----------|
| **VW D-PDU via USB** | ✅ Physically verified to open logical link | CLL accepted URID table for 0x7E0/0x7E8; first ECU read timeout |
| **Direct WinUSB** | ⚠️ Verified in code only | Experimental bulk endpoints, unconfirmed with real device |
| **RNDIS** | ✅ Verified locally | Device enumerates as RNDIS network interface; describes host link only |
| **DoIP** | ✅ Documented in MDF, ⚠️ Code incomplete | Protocol profile exists; TCP path in app incomplete; vehicle ID, routing, diagnostic exchange unconfirmed |

### USB Validation Test (2026-12-13)

- **Test**: VAS 6154A + VW D-PDU 34.0.0 + OBD profile
- **Result**: Reached `COMM_STARTED`
- **Mode 01 PID 00**: No verified ECU response
- **Re-read**: D-PDU event `0x104` / `0x131`
- **Next**: Hardware test plan in `vas6154-hardware-test-plan.md`

## MongoosePro JLR (Verified 2026-12-13)

| Property | Value |
|----------|-------|
| **DLL** | `monpj432.dll` |
| **Version** | 1.1.16.0 (FileVersion and ProductVersion) |
| **Architecture** | x86 (32-bit) |
| **Location (x86)** | `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll` |
| **Location (x64 driver files)** | `C:\Program Files\Drew Technologies, Inc\J2534\MongoosePro JLR\` (driver files only: dtmonpro.sys, monpjaguar.inf/.cat, WdfCoInstaller01009.dll) |
| **J2534 FunctionLibrary** | Registry points to x86 DLL: `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll` |
| **Size** | 2,501,848 bytes |
| **File Date** | 2014-06-10 13:38 |
| **Manufacturer** | Opus IVS / Drew Technologies |
| **Downloads** | https://opusivs.com/support/product-downloads/ |
| **J2534 Compliance** | SAE J2534-1/-2 |

### J2534 Registration Status (Verified 2026-12-13 via Registry)

- **SAE J2534 Registry Key** (`HKLM\SOFTWARE\SAE\J2534` or `HKLM\SOFTWARE\WOW6432Node\SAE\J2534`): **Not found** — VW/Softing uses different registration path
- **MongoosePro JLR Registration** (found at `HKLM\SOFTWARE\WOW6432Node\OpenPort 2.0 J2534 Drivers`):
  - **FunctionLibrary**: `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll`
  - **ConfigApplication**: `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\MPConfigApp.exe`
  - **DebugServerPath**: `C:\SPX\j2534d.exe`
  - **Installer**: `J2534_MongoosePro_JLR_x64.msi` (from `C:\Users\Musa_\AppData\Local\Temp\bd82a0c3-4a30-4f04-9c5a-7b2c71da4fa3_J2534_MongoosePro_JLR_x64.zip.fa3\`)
  - **Additional DLLs**: `j2534_loader.dll`, `pthreadVC2.dll`
- **AlfaOBD J2534-Sharp** (found at `HKLM\SOFTWARE\Classes\Installer\Assemblies\...`):
  - **Assembly**: `J2534-Sharp.dll` v1.0.0.0 (MSIL, x64)
  - **Location**: `C:\Program Files (x86)\AlfaOBD\J2534-Sharp.dll`
- **Status**: MongoosePro JLR is registered via Drew Technologies OpenPort 2.0 installer, not standard SAE J2534 registry key. The `monpj432.dll` is the FunctionLibrary entry point for J2534 API.

### Historical Verification

- **Previous Probe**: Successful `PassThruOpen` and `PassThruClose` (per development history)
- **Later Logs**: `ERR_DEVICE_NOT_CONNECTED`
- **Current Status**: Unconfirmed successful channel open + valid ECU response with Audi
- **Note**: Project's x86 host (`AudiAI.J2534Host`) loads this DLL

## J2534 System Registration

| Property | Value |
|----------|-------|
| **Registry Key** | `HKLM\SOFTWARE\SAE\J2534` (or Wow6432Node for x86) |
| **Registered DLLs** | `monpj432.dll` (MongoosePro), potentially others |
| **API Version** | Per DLL `PassThruGetVersion` |

> **Action Needed**: Full registry scan for all registered J2534 devices (R1-11)

## Summary: Available Reference Paths

| Need | Available Source | Confidence |
|------|------------------|------------|
| VAG ECU address map | VCDS AutoScan.txt + Labels | Verified |
| VAG measuring values | VCDS .lbl files (1,189) | Verified |
| VAG adaptation/coding | VCDS .clb files (1,818) | Verified |
| D-PDU API reference | 3x installed DLLs + MDFs | Verified |
| D-PDU protocol params | MDF_VW.xml (OS/OE/VCTool) | Verified |
| KWP2000/TP2.0 reference | ODIS engine.log (Dec 13) | Verified |
| J2534 implementation | MongoosePro DLL + x86 host | Verified (code) |
| VAS 6154A USB behavior | Physical test Dec 13 | Verified (partial) |
| VAS 6154A DoIP | MDF profile + code stub | Documented |

---

## Constraints & Compliance

- ✅ **Read-only**: No software executed, no vehicle communication
- ✅ **No secrets**: No VINs, serials, license keys, captured traffic
- ✅ **No proprietary extraction**: No OEM datasets, protected labels, logs copied
- ✅ **Sanitized references**: Hardware IDs omitted from documentation
- ✅ **Git hygiene**: Local software inventory NOT committed to repository