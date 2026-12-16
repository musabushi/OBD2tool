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

## Key Findings

1. **Transport is TP2.0 over CAN** (protocol 100, `MSP_VW2000LP_on_TP20`), NOT ISO-TP (protocol 2) or functional OBD (protocol 10). The ECU identification uses KWP2000 application layer (`1A 9B`/`5A 9B`) inside TP2.0 transport.

2. **No UDS on this ECU** - ODIS log shows UDS Tester Present failed, then KWP2000/TP20 link went to COMMUNICATION. ECU 01 uses KWP2000 only.

3. **ODIS uses `LL_EnginContrModul1KWP2000CAN20` link** - 17 links with `KWP2000CAN20` suffix were IDENTIFIED, including Engine (01) and Gateway (19).

4. **No authoritative KWP2000 service table for SIMOS71** - The VW MDF describes transport parameters but not application-layer services. VAG KWP2000 services differ from standard ISO 14230-3.

5. **Measuring blocks (MWB) are vendor-specific** - VAG MWB numbers (e.g., 001, 002, 030) require a mapping table per ECU variant. No public documentation for BSE/SIMOS71.

## Required Evidence for Implementation

Before any KWP2000 service beyond identification can be implemented, the following must be provided:

1. **Service definition** - Exact KWP2000 SID, request format, positive/negative response format
2. **Reference response** - Sanitized byte capture from verified tool (ODIS/VCDS) on BSE/SIMOS71
3. **Scaling/decoding rules** - For measuring blocks: formula, unit, valid range
4. **Addressing confirmation** - Physical vs functional addressing for each service
5. **Timing parameters** - P2/P3/P4 times from MDF or empirical measurement

## Current Implementation Status

| Feature | Status |
|---------|--------|
| TP2.0 channel setup + `1A 9B` identification | **IMPLEMENTED & TESTED** |
| KWP2000 DTC retrieval | **BLOCKED** |
| KWP2000 Measuring blocks | **BLOCKED** |
| KWP2000 VIN read | **BLOCKED** |
| KWP2000 Freeze Frame | **BLOCKED** |

## Next Steps

1. Obtain VCDS/ODIS reference logs for DTC read (`18`/`58`?) and measuring blocks on BSE/SIMOS71
2. Document exact request/response byte sequences
3. Implement only services with complete evidence
4. Keep all undocumented operations blocked per diagnostic-safety.md

## References

- [ODIS Service 26.0.1 log] - Private, 13 Dec 2026
- [VW D-PDU OS 34.0.0 MDF_VW.xml] - `VAS6154_TP20_CAN1_HS_OBD6_14`
- [ACTIA IME TP2.0 example] - `1A 9B`/`5A 9B` for different ECU
- [ISO 14230-3] - KWP2000 application layer standard (reference only)
- [Diagnostiksäkerhet](../diagnostic-safety.md) - Project safety rules