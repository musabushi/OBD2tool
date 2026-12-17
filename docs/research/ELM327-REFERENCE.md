# ELM327 reference

The Elm Electronics datasheet documents the interpreter's host-side serial interface and its vehicle-side protocols. A finished adapter supplies its own host transport. All command semantics here are documented for the genuine ELM327. Support and behavior on a specific compatible adapter require evidence for its firmware. [ELM327DSH v1.4b, pp. 1, 7–10](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=1) · [ELM327DSK version history, pp. 91–92](https://www.elmelectronics.com/wp-content/uploads/2017/01/ELM327DS.pdf#page=91)

## Host commands and protocol selection

| Command | Documented behavior | Elm Electronics source |
|---|---|---|
| `AT I`, `AT @1`, `AT @2` | Report the version string, description and stored device identifier respectively. `AT @2` can return `?` if the manufacturer has left the identifier unset. Treat the banner as self-reported firmware metadata and keep the identifier out of shared records. | [ELM327DSH, pp. 9, 26](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=26) |
| `AT @3 <12 characters>` | Stores the identifier permanently. Keep it out of discovery and diagnostics. | [ELM327DSH, p. 26](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=26) |
| `AT Z`, `AT D`, `AT WS` | Reset the interpreter, set options to defaults, or perform a warm start respectively. | [ELM327DSH, pp. 9, 14, 26](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=9) |
| `AT E0` / `AT E1`, `AT L0` / `AT L1`, `AT H0` / `AT H1`, `AT S0` / `AT S1` | Control echo, linefeeds, header display and spaces respectively. `AT AR` restores automatic receive addressing and takes no argument. | [ELM327DSH, pp. 9–11](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=9) |
| `AT SP h`, `AT TP h` | Select or try the protocol identified by hexadecimal digit `h`. `AT SP 0` selects automatic search. See the datasheet for selection memory and the `Ah` forms. | [ELM327DSH, pp. 23–25](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=23) |
| `AT DP`, `AT DPN` | Report the current protocol description or hexadecimal protocol number respectively. For a selected protocol with automatic search enabled, the description has an `AUTO` prefix and the number has an `A` prefix. For instance, `A6` denotes protocol 6 with automatic search enabled. These commands report adapter state and can respond before an ECU exchange. | [ELM327DSH, p. 15](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=15) |
| `AT ST hh` | Response timer in roughly 4 ms steps by default. Adaptive timing uses it as a ceiling. On v1.4b, `00` restores the default timer and factory PP 03 gives approximately 200 ms. | [ELM327DSH, pp. 25, 55](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=25) |
| `AT RV`, `AT MA`, `AT RTR`, `AT WM <bytes>` | Read the voltage input, monitor traffic, send a CAN Remote Transmission Request, or configure the ISO/KWP wakeup message respectively. Only `AT RV` is part of the adapter-local voltage inquiry. | [ELM327DSH, pp. 9–10](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=9) |

| Value | Vehicle protocol |
|---|---|
| `0` | Automatic search |
| `1`, `2` | SAE J1850 PWM 41.6 kbit/s, VPW 10.4 kbit/s |
| `3` | ISO 9141-2, 5-baud initialization |
| `4`, `5` | ISO 14230-4, 5-baud or fast initialization respectively |
| `6`, `7` | ISO 15765-4 at 500 kbit/s, 11-bit or 29-bit CAN IDs respectively |
| `8`, `9` | ISO 15765-4 at 250 kbit/s, 11-bit or 29-bit CAN IDs respectively |
| `A` | SAE J1939, default 29-bit CAN at 250 kbit/s |
| `B`, `C` | User-defined CAN protocols. Settings depend on programmable parameters. |

[ELM327DSH, pp. 23–24](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=23)

## CAN formatting, filtering and flow control

| Command | Documented behavior | Elm Electronics source |
|---|---|---|
| `AT AL`, `AT NL` | Allow long messages or restore normal-length handling. Both are argument-free. In the documented CAN single-frame case with formatting disabled, the interpreter can send eight data bytes without `AT AL`. | [ELM327DSH, pp. 11, 20, 44](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=44) |
| `AT CAF0`, `AT CAF1` | Turn CAN automatic formatting off or on. `CAF1` is the factory default and generates outgoing protocol control information (PCI) for suitable requests. With `CAF0` the host supplies the PCI. Padding can still apply. `AT H1` affects how received data is displayed with `CAF1`. | [ELM327DSH, p. 12](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=12) |
| `AT CFC0`, `AT CFC1` | Turn automatic Flow Control replies to ISO 15765 First Frames off or on. This is independent of CAF. `CFC1` is the factory default. | [ELM327DSH, pp. 12–13](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=12) |
| `AT FC SH hhh` or `AT FC SH hhhhhhhh` | Set the Flow Control reply CAN ID for mode 1. The input is 3 or 8 hex digits for 11-bit or 29-bit IDs respectively. | [ELM327DSH, p. 15](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=15) |
| `AT FC SD <1–5 data bytes>` | Set the Flow Control reply bytes used in modes 1 and 2. ISO-TP Flow Control data includes block size and STmin. The configured bytes apply to the emitted Flow Control reply. | [ELM327DSH, pp. 15, 44, 46](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=46) |
| `AT FC SM 0`, `AT FC SM 1`, `AT FC SM 2` | Select the default reply, a custom CAN ID plus custom data, or custom data with an adapter-supplied ID. Set the required header and data before selecting a custom mode. | [ELM327DSH, pp. 15, 46](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=46) |
| `AT CF hhh` / `AT CF hhhhhhhh`, `AT CM hhh` / `AT CM hhhhhhhh` | Set the CAN ID filter and filter mask respectively. Input widths are hex digits. | [ELM327DSH, p. 13](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=13) |
| `AT SH`, `AT CP hh`, `AT CRA`, `AT CS` | Use `SH` to set the transmit header and `CP` for the upper five bits of the 29-bit CAN ID. Use `CRA hhh` or `CRA hhhhhhhh` to set the receive CAN ID filter, and argument-free `CRA` to reset receive filters. `CS` reports CAN status counts. | [ELM327DSH, pp. 13–14, 23, 38](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=13) |

The manufacturer command list has no bare `AT CAF`, `AT CFC` or `AT FC` operation. It also has no `AT SA` receive-ID command, `AT FT` flow-control timeout, or `AT VB` / `AT VP` voltage query. See the [STN reference](STN-REFERENCE.md) for the documented ST extensions. [ELM327DSH command summary, pp. 9–10](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=9)

## Framing and diagnostic results

- Send ASCII command text with a carriage return. Buffer received bytes to the `>` prompt and allow command echo, CR/LF and arbitrary read boundaries. A bare carriage return repeats the previous command, so avoid using it as a sync probe. `?` is the documented syntax or unrecognized-command response. [ELM327DSH, pp. 7–8](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=7)
- `SEARCHING...` is progress. `NO DATA`, `UNABLE TO CONNECT`, `STOPPED` and bus errors carry distinct outcomes. A prompt terminates the adapter exchange, while success depends on a valid correlated payload. For CAN, header and formatting settings affect line shape. Formatted multi-frame replies can contain a length and indexed data lines. [ELM327DSH, pp. 12, 44, 71–74](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=71)
- A Mode 01 request such as `01 0C` expects mode `41`, the echoed PID and validated data. When present, a negative response needs the requested service and NRC checked before classification. Mode 03 and 07 have no request PID and need a service-specific parser and correlation. [ELM327DSH, pp. 29–31](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=29) · [SAE J1979](https://saemobilus.sae.org/standards/j1979_202505-e-e-diagnostic-test-modes) · [R6 implementation plan](ELM327-IMPLEMENTATION-PLAN.md)
- The initial CAN path uses adapter-managed Flow Control. The host validates and normalizes the adapter's formatted reply. A raw-CAN path with application-managed ISO-TP needs its own qualified frame boundary, timing, filtering and Flow Control handling. [ELM327DSH, pp. 44–46](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=44) · [ISO 15765-2](https://www.iso.org/standard/84211.html)

For VW TP1.6, TP2.0 and KWP1281 scope, see [Protocol Research](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20). An ELM327-compatible identity response gives no qualification for manufacturer-specific VAG transports, or for any particular Bluetooth, Wi-Fi or USB implementation. [Adapter matrix](ADAPTER-COMPATIBILITY-MATRIX.md)
