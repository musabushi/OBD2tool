# Phase 5B hardware validation · VAS 6154A USB / VW TP2.0

**Passed on 2026-12-14 (CET).** Tested diagnostics commit `cd0ca8a` with the VW OS D-PDU API 34.0.0 x64, its matching MDF, and one VAS 6154A connected over USB on Windows. The trace runner called the commit's TP2.0 identification path through the native API and recorded its events. The vehicle was parked with ignition on and engine off. The operator approved one channel start and one read.

## Vehicle and reference

The owner confirmed the installed engine code **BSE**, privately matched the chassis VIN to the 2026-12-13 ODIS Service report, and confirmed the same chassis was used in the earlier DiagCore USB test. The earlier **BGU** label was a DiagCore profile selection with no ECU identification. ODIS and the live read identify engine ECU `01` as **SIMOS71**, part `06A906033EH`, software `9429`. The report retains no VIN, adapter serial, engine serial, or raw identification data.

## Runtime resource discovery

The earlier USB-only discovery returned one resource per exact bus, protocol and pin query for the selected VAS module type `0x0E`. Each `PDUGetResourceIds` returned `0x00000000`. The live read independently resolved the TP2.0 resource again.

| Protocol | Protocol ID | DLC pins | Resource ID observed |
|---|---:|---|---|
| Physical ISO-TP (`ISO_15765_3_on_ISO_15765_2`) | 2 | 6/14 | `0x30030001` |
| Functional OBD (`ISO_OBD_on_ISO_15765_4`) | 10 | 6/14 | `0x30030004` |
| VW TP2.0 (`MSP_VW2000LP_on_TP20`) | 100 | 6/14 | `0x30030005` |
| VW TP1.6 (`MSP_VW2000LP_on_TP16`) | 101 | 6/14 | `0x30030006` |
| KW1281 over TP1.6 | 104 | 6/14 | `0x30030007` |
| KW1281 over K-Line | 103 | 7 | `0x30030211` |

These IDs describe this installation and selected module. Only the TP2.0 route carried the approved Phase 5B read.

## Live request, correlation and timing

| Stage | Native return | Observed result |
|---|---|---|
| API and USB module | `0x00000000` for `PDUConstruct`, `PDUGetModuleIds`, `PDUModuleConnect`, and `PDUGetStatus` | One VAS candidate. Module moved from `AVAILABLE` (`0x8063`) to `READY` (`0x8060`). |
| Resource and logical link | `0x00000000` for object ID lookup, resource discovery, CLL creation, ComParam reads, URID table read/set, and `PDUConnect` | Resource `0x30030005`, tester logical address `00`, ECU logical address `01`, URID `1`. |
| Channel start | `0x00000000` for `PDUStartComPrimitive(STARTCOMM)`, event reads and subsequent CLL status query | CoP `0x00000001` reached `FINISHED` (`0x8012`) after 84.19 ms. CLL reached `COMM_STARTED` (`0x8052`). |
| Identification read | `0x00000000` for `PDUStartComPrimitive(SENDRECV)` and the result and status event reads | One `1A 9B` request. CoP `0x00000002`, URID `1`, positive `5A 9B` result of 48 total bytes after 186.37 ms. The same CoP reached `FINISHED` after 202.45 ms. |
| Cleanup | `0x00000000` for `PDUDisconnect`, `PDUDestroyComLogicalLink`, `PDUModuleDisconnect`, and `PDUDestruct` | Resources released in that order. About 6.53 s elapsed from the disconnect return through the destructor return. |

Times for the two primitives are host stopwatch measurements from application invocation to the observed D-PDU event. The run lasted about 13.22 s including setup and cleanup. The trace recorded one channel start and one diagnostic request. No cancellation, retry, fallback, or write service was exercised.

## ODIS comparison

The full 48-byte DiagCore payload matched the historical ODIS engine ECU `01` response **byte for byte** on `LL_EnginContrModul1KWP2000CAN20`. Its first two bytes were `5A 9B`, followed by the identification record. The comparison used the engine request and response in `engine.log.1` at request line 4960 and response lines 4967–4969. The saved ODIS CAN trace independently contains 18 matching responses on tester TX `0x741` / RX `0x300` after TP2.0 channel setup on `0x200` / `0x201`. The live application captured CoP and URID through D-PDU. Live CAN arbitration IDs remain independently unverified. The VW driver addressed the channel to ECU `01`. The pre-negotiation URID template reported TX `0x740`.

## Remaining limits

- One adapter, vehicle, ECU variant and request were tested. Fresh-session repeatability, recovery after failed reads, and further ECU services still require separate hardware qualification.
- The result establishes physical KWP2000 identification over TP2.0. Physical ISO-TP OBD, J2534, and live measurements remain unverified by this run.
- The native correlation was recorded through the qualification tool. The production session manager, workspace, and UI were outside the hardware run.
- ODIS reports and raw native data stay local. The report retains protocol values and non-unique ECU descriptors only.

[Validation levels](hardware-validation.md) · [Hardware procedure](vas6154-hardware-test-plan.md) · [Phase 5C plan](../architecture/tp20-phase5c-production-plan.md)
