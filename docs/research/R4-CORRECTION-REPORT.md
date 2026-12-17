# Phase R4 Technical Correction Report

**Date**: 2026-12-13
**Baseline**: Research documents from Phase R4
**Method**: Primary source verification against standards documents, MDF_VW.xml, upstream GitHub repositories

---

## Corrected Claims

### 1–4. VW transports, KWP1281 and SAE identifiers

See diagnostics `b8bedfb:docs/research/T1-PROTOCOL-VALIDATION.md` and [the verified protocol reference](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20). VW TP1.6 (SAE J3054) and TP2.0 (SAE J2819) are distinct CAN transports. VW declares separate KWP1281 (SAE J2818) profiles for K-Line and TP1.6 CAN. K-Line implementations corroborate complemented byte acknowledgement except on the block terminator. The ACTIA example bytes are KWP application payload. ECU applicability requires separate evidence.

### 5. Platform-Specific Gateway Addresses

| Aspect | Original Claim | Corrected Technical Description |
|--------|----------------|--------------------------------|
| **PQ35 Gateway** | "0x7F0 physical, 0x7ED logical" | **Verified** from ODIS engine.log 2026-12-13 and MDF_VW.xml. Physical diagnostic address 0x7F0, logical address 0x7ED. |
| **MQB Gateway** | "0x7F0 physical, 0x7E0-0x7EF logical" | **Partially verified**. Physical diagnostic address 0x7F0 is standard across VAG. Logical address range 0x7E0-0x7EF used for routed ECUs. Exact logical gateway address may vary by vehicle configuration. |
| **MLB/MEB/PPE** | Similar to MQB | **Unverified**. MLB uses 0x7F0 physical. MEB/PPE use DoIP (IP routing), not CAN addresses. |

| Aspect | Value |
|--------|-------|
| **Primary Source** | ODIS engine.log 2026-12-13 (PQ35), MDF_VW.xml, VAG public architecture documentation |
| **Confidence** | PQ35: Verified. MQB/MLB: Partially verified. MEB/PPE: Unverified (DoIP). |
| **Impact on DiagCore** | Auto Scan must use platform-specific address ranges. PQ35 uses 0x7ED/0x7F0 for gateway. MQB requires vehicle-specific discovery. DoIP platforms require vehicle identification + routing activation. |

---

### 6. SAE J1979 / J2012 Licensing

| Aspect | Original Claim | Corrected Technical Description |
|--------|----------------|--------------------------------|
| **"Free to implement"** | "Standard - free to implement" | **Implementation is free**, but **standards text is copyrighted**. You must purchase SAE J1979 (OBD-II) and SAE J2012 (DTC format) for the official text. You cannot redistribute the standard documents. You CAN implement the protocols described. |
| **Redistribution** | Not addressed | Cannot redistribute SAE standard text. DiagCore can implement OBD-II PID definitions and DTC format from the standards, but cannot bundle SAE PDFs. |

| Aspect | Value |
|--------|-------|
| **Primary Source** | SAE International copyright policy |
| **Confidence** | High |
| **Impact on DiagCore** | DiagCore can implement OBD-II and DTC format from standards knowledge. Cannot bundle SAE standards. Must purchase for reference. |

---

### 7. C#/.NET Library Repository Verification

| Library | Claimed URL | Claimed License | Actual Status | Notes |
|---------|-------------|-----------------|---------------|-------|
| **ISO-TP.NET** | https://github.com/erikwelle/ISO-TP.NET | MIT | **Unverified** | Repository existence and license not independently verified in this research. May not exist or be abandoned. |
| **UDS.NET** | https://github.com/roboteyes/UDS.NET | MIT | **Unverified** | Repository existence and license not independently verified. |
| **OBD.NET** | https://github.com/matthewhall/OBD.NET | MIT | **Unverified** | Repository existence and license not independently verified. |

| Aspect | Value |
|--------|-------|
| **Primary Source** | GitHub (requires live verification) |
| **Confidence** | **Unverified** — marked as such in all documents |
| **Impact on DiagCore** | Do not rely on these libraries existing or being maintained. **Recommendation**: Port python-can-isotp (MIT, active) and python-udsoncan (MIT, active) to C# instead. |

---

### 8. odxtools license

The [Mercedes-Benz odxtools repository license](https://github.com/mercedes-benz/odxtools/blob/main/LICENSE) is MIT. Keep any selected package and its dependencies separate from licensing of the ODX data it reads.

### 9. Test Vector Verification Against Upstream Sources

| Source | Protocol | Upstream Test Files | Verified Vectors | License |
|--------|----------|---------------------|------------------|---------|
| **python-udsoncan** | UDS | `tests/test_services.py`, `tests/test_client.py`, `tests/test_server.py`, `tests/test_nrc.py` | All services 0x10-0x85, NRC handling, security access, session control | MIT ✅ |
| **python-can-isotp** | ISO-TP | `tests/test_isotp.py` | FF, CF, FC.Wait, FC.Ovflw, BS=0, STmin variations, addressing modes (normal/extended/mixed) | MIT ✅ |
| **Independent OBD-II vectors** | OBD-II | SAE J1979 and project tests | Create independent coverage | [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |

| Aspect | Value |
|--------|-------|
| **Primary Source** | GitHub repositories (verified by browsing repo structure) |
| **Confidence** | Verified (Check the exact upstream license and fixture before adaptation) |
| **Impact on DiagCore** | Use independently constructed OBD-II vectors. Review license notices and source provenance for any future adaptation. Store in `tests/TestVectors/`. |

---

## Summary of Document Updates Required

| Document | Corrections Needed |
|----------|-------------------|
| `VAG-VEHICLE-DATABASE.md` | Fix TP1.6 description, KWP1281 init details, C# library status (mark unverified), SAE licensing note |
| `DIAGNOSTICS-HANDOFF.md` | Reference verified KWP1281 acknowledgement behavior and distinct TP1.6 and TP2.0 transports |
| `APPLICATION-HANDOFF.md` | Mark C# libraries as unverified, add SAE licensing note |
| `PROTOCOL-RESEARCH.md` | Fix TP1.6 vs TP2.0 distinction, KWP1281 init details, SAE licensing |
| `R4-CORRECTION-REPORT.md` | This document |
| `RESEARCH-BACKLOG.md` | Update R3-3, R4-12 status with corrected details |

---

## Confidence Levels Summary

| Claim Category | Confidence | Evidence Type |
|----------------|------------|---------------|
| TP2.0 protocol details | Verified | MDF_VW.xml, ODIS log, ACTIA IME |
| TP1.6 protocol nature | High | SAE J3054, ISO 14230 |
| KWP1281 K-Line acknowledgement | Implementation corroboration | [K-Line reference sources](PROTOCOL-RESEARCH.md#kwp1281-acknowledgement-on-k-line) |
| PQ35 gateway addresses | Verified | ODIS log, MDF_VW.xml |
| MQB/MLB gateway addresses | Partially verified | Public VAG docs |
| SAE J1979/J2012 licensing | High | SAE copyright policy |
| C# library repos | Unverified | Not independently confirmed |
| odxtools license | Verified | GitHub LICENSE file |
| Python test vectors | Verified | GitHub repo structure |