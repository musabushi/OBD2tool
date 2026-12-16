# R6 quality report

**Decision** — The independent technical review is approved as the basis for this documentation correction. The first implementation remains a proposal for the user's confirmed physical adapter. Hardware identification and diagnostics are pending separately authorized runs.

## Evidence reviewed

| Area | Finding | Confidence and source |
|---|---|---|
| ELM327 command syntax | `AT DP` reports protocol text and `AT DPN` reports the number. `AT AL` / `AT NL` take no arguments. `AT CAF0` / `AT CAF1` select CAN formatting. `AT CFC0` / `AT CFC1` independently select automatic Flow Control. `AT FC SH`, `AT FC SD` and `AT FC SM` configure the reply. | Manufacturer-documented for genuine ELM327. [Elm Electronics v1.4b, pp. 10–15, 46](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=10) · [ELM327 reference](ELM327-REFERENCE.md) |
| CAN addressing, filtering and timeouts | `AT CF` is the filter, `AT CM` is the mask, `AT CRA` controls the receive filter, and `AT CS` displays CAN status. `AT ST hh` is the response timer, and `AT MA` monitors traffic. | Manufacturer-documented. [Elm Electronics v1.4b, pp. 9–10, 13–14, 25](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=9) |
| STN commands | OBDLink documents `AT DP` and `AT DPN` as compatibility queries. `STPRS` and `STPR` are the corresponding native commands. `STCTOR` is the documented extension for CAN Flow Control and Consecutive Frame receive timeouts. | Manufacturer-documented for the specified family. The R6 claims about a J1939 overload of `AT DP` and generic STN1170 radio configuration were removed. [OBDLink FRPM rev. F, pp. 15, 35, 39](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=15) · [STN reference](STN-REFERENCE.md) |
| Host transport | Konnwei documents BLE for KW902/KW903 variants and separate Wi-Fi variants. An older KW902 catalog lists Bluetooth Classic SPP. The user's unit, its command firmware, USB serial support and the KW904 transport are unresolved. | Vendor documentation and an archived catalog. [Adapter matrix](ADAPTER-COMPATIBILITY-MATRIX.md) |
| VAG protocol boundaries | TP1.6 and TP2.0 are distinct CAN transports. VW's MDF lists separate KW1281 profiles for K-Line and TP1.6 CAN. The reviewed K-Line implementations use a complemented byte acknowledgement on each block byte except the terminator, alongside separate protocol-level acknowledgement blocks. | Validated diagnostic documentation plus source-level corroboration for K-Line. Diagnostics `b8bedfb:docs/research/T1-PROTOCOL-VALIDATION.md` · [Protocol research](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |
| Reuse and licenses | The session/client, OBD payload parser and PID decoder already exist. The initial milestone selects no third-party dependency. | Verified in local code and upstream metadata. [Implementation plan](ELM327-IMPLEMENTATION-PLAN.md#reusable-boundary) · [License review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) |

## Acceptance and evidence

| Check | Expected evidence |
|---|---|
| Adapter identity and host endpoint | Non-unique model/variant, Windows endpoint type, firmware banner and successful adapter-local command exchange. Record discovery and command exchange as distinct results. [Read-only identification procedure](BLUETOOTH-OBD-ADAPTERS.md) |
| ELM327 command framing | Simulator or byte-level double exercises echo, line endings, fragmented prompt, progress, adapter status, malformed data and back-to-back exchanges. A banner string is self-reported firmware metadata. |
| Ownership, interruption and recovery | Tests distinguish timeout, cancellation, disconnect, adapter error, ECU negative response, malformed data and protocol-defined empty results. A timed-out exchange is drained or the link retired before reuse. |
| Read-only OBD path | A separate authorized vehicle test correlates one Mode 01 support bitmap and one advertised PID with the intended responder, positive service, echoed PID and expected data length. Verify wrong and multiple responders are handled without ambiguous attribution. |
| Provenance | Outcomes explicitly identify a simulator, byte-level double, adapter-local test or correlated vehicle operation. Logs shared with the project omit unique identifiers, credentials and raw payload captures. [Project verification levels](../knowledge-base/hardware-validation.md) |

## Implementation recommendation

Use the existing session and OBD-II components behind one transport-independent ELM327 command handler. Implement only the confirmed host transport. For a qualified CAN path, use adapter-managed ISO-TP and normalize the adapter's output. Consider application-managed ISO-TP only as separate raw-CAN work. The exact Konnwei variant, endpoint and firmware behavior, the applicable vehicle profile and correlated responder are still open. [Implementation plan](ELM327-IMPLEMENTATION-PLAN.md)

## Documentation checks

- The working-tree and staged Git diff checks passed. The internal links in the R6 files and edited lines resolved.
- Redacted Gitleaks reported no findings in the added lines. A full workspace scan reported one existing generic API-key match. Its value is an unchanged vehicle catalog profile key.
- This change contains Markdown research and skills. No builds, application tests, adapter identification or ECU communication were run.
