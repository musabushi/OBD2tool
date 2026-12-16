# Source Registry

Catalog of all research sources with versions, access methods, and confidence levels.

## Local Installed Software

| Source | Version | Location | Access Method | Last Verified | Confidence |
|--------|---------|----------|---------------|---------------|------------|
| VCDS (Ross-Tech) | 26.9.0.3 (VCDS.EXE) | `C:\Ross-Tech\VCDS\` | Read-only file inspection | 2026-12-13 | Verified |
| ODIS Engineering | 22.0.0 | `C:\Program Files\OE` | Read-only file inspection (per knowledge-base) | 2026-12-13 | Documented |
| VW D-PDU API OE | 34.0.0 | `C:\Program Files\VW_PDUAPI_OE\` | Read-only file inspection | 2026-12-13 | Verified |
| ODIS Service | 26.0.1 | `C:\Program Files\OS` | Read-only file inspection (per knowledge-base) | 2026-12-13 | Documented |
| VW D-PDU API OS | 34.0.0 | `C:\Program Files\VW_PDUAPI_OS\` | Read-only file inspection | 2026-12-13 | Verified |
| VCTool | 2.6.1.2 | `C:\Program Files\VCTool` | Read-only file inspection (per knowledge-base) | 2026-12-13 | Documented |
| VW D-PDU API VCTool | 34.0.0 x64 | Not found at documented path | Read-only file inspection | 2026-12-13 | Unconfirmed |
| MongoosePro JLR DLL | 1.1.16.0 (x86) | `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll` | File inspection | 2026-12-13 | Verified |
| MongoosePro JLR J2534 Registration | OpenPort 2.0 | `HKLM\SOFTWARE\WOW6432Node\OpenPort 2.0 J2534 Drivers` | Registry inspection | 2026-12-13 | Verified |
| AlfaOBD J2534-Sharp | 1.0.0.0 (x64 MSIL) | `C:\Program Files (x86)\AlfaOBD\J2534-Sharp.dll` | Registry + file inspection | 2026-12-13 | Verified |
| VAS 6154A Hardware | Firmware TBD | USB / RNDIS / DoIP | Physical connection (requires auth) | 2026-12-13 | Verified (USB) |

## Local Documentation & Configuration Files

| File | Source | Version | Location | Purpose |
|------|--------|---------|----------|---------|
| `MDF_VW.xml` | VW D-PDU OS | 34.0.0 | `C:\Program Files\OS\VW_PDUAPI_OS\MDF_VW.xml` | Protocol profiles, resource definitions, CAN parameters |
| `MDF_VW.xml` | VW D-PDU OE | 34.0.0 | `C:\Program Files\OE\VW_PDUAPI_OE\MDF_VW.xml` | OE variant of protocol profiles |
| `MDF_VW.xml` | VW D-PDU VCTool | 34.0.0 | `C:\Program Files\VCTool\VW_PDUAPI_VCTool\MDF_VW.xml` | VCTool variant |
| `CDF_*.xml` | VW D-PDU | 34.0.0 | Respective PDUAPI dirs | Channel definition files |
| `PDUAPI_VW.dll` | VW D-PDU | 34.0.0 x64 | Respective PDUAPI dirs | Native DLL, PE exports verified |
| `AutoScan.txt` | VCDS | 26.9.0 | `C:\Ross-Tech\VCDS\AutoScan.txt` | ECU address reference list (338 lines, chassis codes + ECU addresses) |
| `.lbl` files | VCDS | 26.9.0 | `C:\Ross-Tech\VCDS\Labels\` | 1,189 label files for measuring values (verified) |
| `.clb` files | VCDS | 26.9.0 | `C:\Ross-Tech\VCDS\Labels\` | 1,818 CLB files for adaptation/coding (encrypted, not readable) |
| `engine.log` | ODIS Service | 26.0.1 | ODIS log directory | KWP2000 session reference (Dec 13, 2026) |

## Standards & Specifications

| Standard | Version | Access | URL | Relevance |
|----------|---------|--------|-----|-----------|
| SAE J1979 | 2002-04 / later | SAE Mobilus (paid) | https://saemobilus.sae.org/standards/j1979 | OBD-II Modes 01-09 |
| SAE J1979-DA | 2017+ | SAE Mobilus | Digital Annex | Extended PIDs |
| ISO 14229-1 | 2020/2023 | ISO (paid) | https://www.iso.org/standard/87962.html | UDS services |
| ISO 14229-2 | 2021 | ISO | UDS transport |
| ISO 15765-2 | 2016/2022 | ISO | https://www.iso.org/standard/84211.html | ISO-TP on CAN |
| ISO 15765-3 | 2004/2022 | ISO | ISO-TP on CAN-FD |
| ISO 13400-2 | 2019/2023 | ISO | https://www.iso.org/standard/13400-2 | DoIP |
| ISO 22900-2 | 2022 | ISO | https://www.iso.org/standard/78387.html | D-PDU API (MVCI) |
| ISO 14230-2 | 1999/2013 | ISO | KWP2000 data link |
| ISO 14230-3 | 1999/2013 | ISO | KWP2000 application layer |
| ISO 9141-2 | 1994 | ISO | K-Line physical |
| SAE J2534-1 | 2015/2019 | SAE | https://netcult.ch/elmue/.../J2534%20PassThrough.pdf | PassThru API |
| SAE J2534-2 | 2015 | SAE | PassThru API for specific vehicles |
| SAE J3054 | 2015 | SAE | TP1.6 protocol |
| ODX (ISO 22901) | 2015+ | ASAM | Diagnostic data exchange |

## Vendor Documentation

| Source | Document | Version | Access | Notes |
|--------|----------|---------|--------|-------|
| Volkswagen erWin | ODIS Requirements | Current | https://erwin.vwgroup-datahub.com/odis-requirements | Licensing, VCI requirements |
| Volkswagen erWin | Repair Information | Current | https://www.vwgroup-datahub.com/erwininfo | Official repair data |
| Softing | D-PDU API Demonstrator | 11.32.002 | Installed with D-PDU | `pduapi_wrapper.h`, `pdu_api.h` reference |
| ACTIA | IME TP1.6/2.0 | Current | https://www.ime-actia.de/ | VW TP protocol reference |
| Ross-Tech | VCDS Tour/Docs | 26.9 | https://www.ross-tech.com/vcds/tour/ | Functional reference |
| PICAN/PEAK | PCAN-UDS API | Current | https://www.peak-system.com/ | UDS DID reference |

## Project Internal Sources

| Source | Location | Type | Last Updated |
|--------|----------|------|--------------|
| AGENTS.md | `/AGENTS.md` | Working rules | 2026-12-13 |
| Knowledge Base | `/docs/knowledge-base/` | Technical references | 2026-12-13 |
| Product Docs | `/docs/product/` | Vision, roadmap, PRD | 2026-12-13 |
| Architecture Docs | `/docs/architecture/` | Target, protocol, adapter | 2026-12-13 |
| Source Code | `/src/` | Implementation | 2026-12-13 |
| Tests | `/tests/` | Test vectors, doubles | 2026-12-13 |
| DEVELOPMENT.md | `/DEVELOPMENT.md` | Development history | 2026-12-13 |
| VAS6154A-USB-INVESTIGATION.md | Root | Hardware investigation | 2026-12-13 |
| PDUAPI-VW-D-PDU.md | Root | D-PDU analysis | 2026-12-13 |

## Open-Source Repositories (To Be Researched)

| Repository | Language | License | Stars | Last Commit | Status |
|------------|----------|---------|-------|-------------|--------|
| python-OBD | Python | GPL-2.0-only (0.7.3) | — | — | [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |
| python-udsoncan | Python | MIT | ~1k | 2024 | Pending |
| python-can | Python | LGPL | ~2k | 2024 | Pending |
| python-can-isotp | Python | MIT | ~500 | 2023 | Pending |
| odxtools | Python | [MIT](https://github.com/mercedes-benz/odxtools/blob/main/LICENSE) | ~300 | 2024 | License verified |
| AndrOBD | Java/Kotlin | GPL-3.0? | ~1k | 2023 | Pending |
| OVMS 3 | C++ | MIT project code, component terms vary | — | — | [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |
| Scapy | Python | GPL-2.0 | ~7k | 2024 | Pending |
| Wireshark | C | GPL-2.0 | ~4k | 2024 | Pending |

---

**Update Protocol**: Add new sources as discovered. Include version, access method, verification date, and confidence level. Cross-reference in RESEARCH-BACKLOG.md.