# STN reference

OBD Solutions documents the STN interpreters and OBDLink command behavior in its Family Reference and Programming Manual (FRPM). The STN1170 product page documents its added single-wire and medium-speed CAN interfaces. Host-side radio, serial interface and firmware depend on the complete adapter model and revision. [OBD Solutions STN1170](https://www.obdsol.com/solutions/chips/stn1170/) · [STN chip family](https://www.obdsol.com/solutions/chips/) · [OBDLink developers and FRPM](https://www.obdlink.com/developers/)

## ELM327 compatibility

| Command or feature | Documented OBDLink/STN family behavior | Manufacturer source |
|---|---|---|
| `AT DP`, `AT DPN` | Print protocol text and number respectively. The FRPM retains them for compatibility and points to `STPRS` and `STPR` respectively. Use each command family's documented protocol table. | [FRPM rev. F, pp. 10, 15, 35](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=15) |
| `AT CP hh` | Set the upper five bits of a 29-bit transmit CAN ID. The FRPM describes `AT DP` as a query in the same manual and gives no J1939 priority overload. | [FRPM rev. F, pp. 14–15](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=14) |
| `AT CAF0` / `AT CAF1`, `AT CFC0` / `AT CFC1`, `AT FC SH` / `SD` / `SM` | Select automatic formatting, enable or disable Flow Control handling, and configure the Flow Control reply respectively. Follow the FRPM for limitations and protocol-specific behavior. | [FRPM rev. F, pp. 11, 13–15](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=11) |
| `AT CF <pattern>`, `AT CM <mask>`, `AT CS` | Set CAN hardware filter pattern, set CAN filter mask, or print CAN status counts respectively. | [FRPM rev. F, pp. 11, 13–14](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=11) |
| `AT BD` | Compatibility buffer-dump command. An `OK` or another response to an unrelated AT command establishes no radio configuration capability. | [FRPM rev. F, pp. 10, 12](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=12) |

## Documented ST extensions

| Syntax | Purpose | Manufacturer source |
|---|---|---|
| `STI`, `STDI`, `STIX` | Firmware ID, device hardware ID and extended firmware information respectively. Use on applicable STN firmware, keeping any unique identifiers out of diagnostics reports. | [FRPM rev. F, pp. 25, 32–33](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=32) |
| `STPR`, `STPRS`, `STPTO <ms>` | Report the current protocol number, report its description, or set the OBD response timeout in decimal milliseconds. | [FRPM rev. F, p. 35](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=35) |
| `STCFCPA <txadd>[ext],<rxadd>[ext]`, `STCFCPC` | Add or clear CAN Flow Control address pairs. Verify any pair against the intended source and route before use. | [FRPM rev. F, pp. 37–38, 60](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=37) |
| `STCTOR <fcTimeout>,<cfTimeout>` | Set ISO 15765-2 receive timeouts for Flow Control and Consecutive Frames, in milliseconds. | [FRPM rev. F, p. 39](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=39) |
| `STCSTM <ms>` | Adjust inter-frame transmit timing. The manual describes separate behavior for legislated CAN and raw CAN. | [FRPM rev. F, p. 39](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=39) |
| `STFPA [pattern], [mask]`, `STFPGA <pgn>[, <target address>]` | Add a CAN pass filter or an SAE J1939 PGN filter. Observe the firmware-specific syntax and command availability. | [FRPM rev. F, pp. 27–28, §8.10](https://www.scantool.net/scantool/downloads/682/obdlink_frpm_f.pdf#page=27) |

Use the [manufacturer bootloader specification](https://www.obdsol.com/solutions/chips/stn1170/#downloads) for separate firmware work. Keep firmware changes, radio configuration, power management and ST-specific extensions outside the first ELM327 milestone. See the [adapter matrix](ADAPTER-COMPATIBILITY-MATRIX.md#documented-host-transports) for device-level transport evidence.
