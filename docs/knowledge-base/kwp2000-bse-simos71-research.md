# KWP2000 Research for BSE/SIMOS71 (Audi A3 8P 2007)

## Verified Evidence (ODIS Service 26.0.1, 13 Dec 2026)

| Item | Value |
|------|-------|
| Vehicle | Audi A3 8P 2007, 1.6 MPI BSE |
| ECU 01 | Motorelektronik (Engine Electronics) |
| ECU Variant | SIMOS71 1.6l 2V |
| Part Number | 06A906033EH |
| Hardware Revision | H03 |
| Software Version | 9429 |
| Diagnostic Address | 01 (logical) |
| Transport | KWP2000/TP2.0 over CAN (DLC 6/14) |
| VW D-PDU Resource | `VAS6154_TP20_CAN1_HS_OBD6_14` (`MSP_VW2000LP_on_TP20`, protocol 100) |
| Identification Service | `1A 9B` (KWP Read ECU Identification) |
| Identification Response | `5A 9B` + data |

## Verified Services

| Service | Request | Response | Status |
|---------|---------|----------|--------|
| ECU Identification | `1A 9B` | `5A 9B` + 48 bytes | **VERIFIED** (ODIS log, byte-for-byte match) |

## Unverified / Blocked Services

| Service | KWP2000 SID | Status | Required Evidence |
|---------|-------------|--------|-------------------|
| Stored DTC Retrieval | Unknown (likely `18`/`58` or vendor-specific) | **BLOCKED** | Authoritative service definition + reference response for BSE/SIMOS71 |
| Measuring Blocks (MWB) | Vendor-specific (likely `21`/`61` or `22`/`62` + block number) | **BLOCKED** | Measuring block definitions + scaling for BSE/SIMOS71 |
| Vehicle Identification (VIN) | Unknown (UDS `0x22 F190` not confirmed on KWP) | **BLOCKED** | Service definition + reference response |
| ECU Hardware/Software Version | Unknown (part of identification `1A 9B` data) | **PARTIAL** | Full parsing of `5A 9B` response payload |
| ReadDataByLocalIdentifier | Vendor-specific | **BLOCKED** | Service definition + reference response |
| Input/Output Control | N/A (write) | **BLOCKED** | Out of scope (read-only only) |

## Offline Decoder Milestone (Checkpoint `84999b0`, 17 Dec 2026)

A reusable **offline** measuring block decoder has been implemented with no physical transport dependency.

| Component | Source | Status |
|-----------|--------|--------|
| Formula table (167 formulas, IDs 1–181) | `kw1281test` `Blocks/SensorValue.cs` (MIT, Greg Menounos) | **OFFLINE VERIFIED** — unit-tested against upstream test vectors |
| Group read parsing (echo + 3-byte cells, trailing 0x25 trim) | `kw1281test` `Tester.Kwp2000Diag.ReadKwp2000MeasuringBlock` | **OFFLINE VERIFIED** — unit-tested with synthetic vectors |
| Label correlation (VCDS .lbl → group/field metadata) | `VagLabelLibrary` + `VagMeasuringBlockDecoder` | **OFFLINE VERIFIED** — unit-tested with temporary label files |

**Upstream pinned:** `gmenounos/kw1281test@1725b4fad9b616c7e8967fe9366d1929b65398ae` (v1.0.15, 2026-12-16, MIT License)

**License notice preserved** in `VagMeasuringBlockDecoder.cs` header and `THIRD-PARTY-NOTICES.md` (to be maintained).

### What the Offline Decoder Does NOT Provide
- ECU-specific group number → field mapping for BSE/SIMOS71
- Physical addressing (CAN IDs) for TP2.0 measuring block requests
- Session prerequisite confirmation (whether `0x10` startDiagnosticSession is required before `0x21` on this variant)
- Timing parameters (P2/P3/P4) for service 0x21 on TP2.0
- Negative response handling for BSE/SIMOS71-specific NRCs

## Key Findings

1. **Transport is TP2.0 over CAN** (protocol 100, `MSP_VW2000LP_on_TP20`), NOT ISO-TP (protocol 2) or functional OBD (protocol 10). The ECU identification uses KWP2000 application layer (`1A 9B`/`5A 9B`) inside TP2.0 transport.

2. **No UDS on this ECU** - ODIS log shows UDS Tester Present failed, then KWP2000/TP20 link went to COMMUNICATION. ECU 01 uses KWP2000 only.

3. **ODIS uses `LL_EnginContrModul1KWP2000CAN20` link** - 17 links with `KWP2000CAN20` suffix were IDENTIFIED, including Engine (01) and Gateway (19).

4. **No authoritative KWP2000 service table for SIMOS71** - The VW MDF describes transport parameters but not application-layer services. VAG KWP2000 services differ from standard ISO 14230-3.

5. **Measuring blocks (MWB) are vendor-specific** - VAG MWB numbers (e.g., 001, 002, 030) require a mapping table per ECU variant. No public documentation for BSE/SIMOS71.

6. **ISO-TP CAN addresses `0x7E0/0x7E8` do NOT apply to VW TP2.0** — TP2.0 negotiates physical request/response IDs dynamically (DestAddr/TesterAddr). Do not assume fixed ISO-TP addressing for KWP2000/TP2.0.

## Required Evidence for Physical Service 0x21 Implementation

Before KWP2000 measuring block read (service 0x21) can be enabled on physical transport:

1. **Service definition** - Exact KWP2000 SID, request format, positive/negative response format for BSE/SIMOS71
2. **Reference response** - Sanitized byte capture from verified tool (ODIS/VCDS) on BSE/SIMOS71
3. **ECU-specific group map** - Which group numbers exist and their field positions for this variant
4. **Addressing confirmation** - Physical vs functional addressing for service 0x21 on TP2.0
5. **Session prerequisite** - Whether `0x10` startDiagnosticSession is required before `0x21` on this variant (variant-specific; do not generalize)
6. **Timing parameters** - P2/P3/P4 times from MDF or empirical measurement

## Current Implementation Status

| Feature | Status |
|---------|--------|
| TP2.0 channel setup + `1A 9B` identification | **IMPLEMENTED & TESTED** |
| KWP2000 DTC retrieval | **BLOCKED** |
| KWP2000 Measuring blocks (physical) | **BLOCKED** — awaiting service evidence |
| Offline measuring block decoder | **IMPLEMENTED & TESTED** — `VagMeasuringBlockDecoder` (checkpoint `84999b0`) |
| KWP2000 VIN read | **BLOCKED** |
| KWP2000 Freeze Frame | **BLOCKED** |

## Next Steps

1. Obtain VCDS/ODIS reference logs for DTC read (`18`/`58`?) and measuring blocks on BSE/SIMOS71
2. Document exact request/response byte sequences for service 0x21
3. Map ECU-specific measuring block groups for BSE/SIMOS71
4. Keep all undocumented operations blocked per diagnostic-safety.md
5. Do not enable physical 0x21 transmission until all evidence items above are satisfied

## References

- [ODIS Service 26.0.1 log] - Private, 13 Dec 2026
- [VW D-PDU OS 34.0.0 MDF_VW.xml] - `VAS6154_TP20_CAN1_HS_OBD6_14`
- [ACTIA IME TP2.0 example] - `1A 9B`/`5A 9B` for different ECU
- [ISO 14230-3] - KWP2000 application layer standard (reference only)
- [Diagnostiksäkerhet](../diagnostic-safety.md) - Project safety rules
- [kw1281test upstream] - https://github.com/gmenounos/kw1281test (MIT, commit 1725b4fa)