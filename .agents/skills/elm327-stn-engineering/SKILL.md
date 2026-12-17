---
name: elm327-stn-engineering
description: Välj och verifiera ELM327- eller STN-adapter för läsande OBD-II i DiagCore. Första milstolpen använder användarens bekräftade fysiska adapter och en bekräftad värdtransport.
activation:
  - Planning ELM327 or STN adapter support in DiagCore
  - Confirming a host transport or designing ELM327 command framing
  - Evaluating adapter-managed ISO-TP, OBD-II parsing or simulator evidence
---

# ELM327 and STN engineering

## Identify the adapter and select one transport

Use [the adapter matrix](../../../docs/research/ADAPTER-COMPATIBILITY-MATRIX.md) and [the Windows identification procedure](../../../docs/research/BLUETOOTH-OBD-ADAPTERS.md). Candidate transports are Bluetooth Classic SPP, BLE GATT, Wi-Fi TCP and USB serial. Konnwei model numbers can cover different variants. The first implementation uses only the transport confirmed for the user's physical unit. Get authorization for the concrete adapter or vehicle test before running it.

## Command syntax

- `AT I` and `AT @1` report the adapter banner and description. Treat the banner as self-reported. `AT @3` writes the adapter identifier and is outside identification.
- `AT DP` reports the current protocol description. `AT DPN` reports the protocol number, with an `A` prefix if automatic search is enabled. Protocol reporting gives no vehicle-side qualification.
- `AT AL` allows long messages and `AT NL` restores normal-length handling. Both are argument-free. `AT CAF0` / `AT CAF1` select CAN automatic formatting. `AT CFC0` / `AT CFC1` independently select automatic Flow Control.
- `AT FC SH` accepts a CAN ID as 3 or 8 hex digits. `AT FC SD` takes 1–5 data bytes. `AT FC SM 0`, `AT FC SM 1` and `AT FC SM 2` select reply modes. `AT CF` configures the CAN ID filter, `AT CM` configures the mask, and `AT CS` reports CAN status.
- The documented STN compatibility meaning of `AT DP` stays a protocol query. The manufacturer documents `STI`, `STDI`, `STPR`, `STPRS` and `STCTOR <fcTimeout>,<cfTimeout>`. Treat these as model- and firmware-dependent. [OBDLink FRPM rev. F, pp. 15, 32, 35, 39](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=15)

Use the [ELM327 reference](../../../docs/research/ELM327-REFERENCE.md), [Elm Electronics v1.4b datasheet, pp. 9–15 and 44–46](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=9) and [STN reference](../../../docs/research/STN-REFERENCE.md) for precise command semantics and revision limits. See [REFERENCE-ANALYSIS.md](../../../docs/research/REFERENCE-ANALYSIS.md#14-konnwei-bluetooth-adapter) for Konnwei adapter inventory status. See [kwp2000-bse-simos71-research.md](../../../docs/knowledge-base/kwp2000-bse-simos71-research.md) for physically verified KWP2000/TP2.0 services (not ELM327/STN).

## Boundaries for implementation and verification

1. Keep bytes and endpoint lifecycle in the transport. Serialize carriage-return commands and read to the prompt in the shared command handler. If synchronization is lost, drain within a bound or retire the connection before allowing a subsequent command.
2. Reuse `IDiagnosticSession`, `DiagnosticSessionManager`, `SessionObdIIClient`, `ObdResponseParser` and the PID decoder. Validate responder, service, PID and data length before accepting a result. Enforce the read allowlist at the transmit boundary.
3. For the first qualified CAN path use adapter-managed Flow Control. Normalizing printed reply lines is host parsing. An application-managed ISO-TP stack requires a separately qualified raw-CAN path and scope. Consult [VAG protocol boundaries](../../../docs/research/PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) when assessing manufacturer transports.
4. Use a byte-level double for command handling, the existing simulator for workflows, and distinct provenance for physical results. Keep parser, transport and vehicle evidence separate. Follow the [implementation plan](../../../docs/research/ELM327-IMPLEMENTATION-PLAN.md) and [R6 quality report](../../../docs/research/R6-QUALITY-REPORT.md).
5. Reuse built-in APIs before selecting a library. The [R6 license review](../../../docs/research/LICENSE-COMPATIBILITY.md#r6-upstream-library-review) records upstream license evidence. Use standards and independent vectors for PID work.
