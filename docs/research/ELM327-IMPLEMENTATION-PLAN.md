# Minimal ELM327 implementation plan

**Status** — Research proposal. Implementation and hardware execution require separate authorization.

Use one confirmed physical adapter, one confirmed Windows host transport and one correlated read-only OBD-II path. Start with a Mode 01 support bitmap (`01 00`) and a Mode 01 PID that the selected responder advertises. Select the host path after the [Windows identification procedure](BLUETOOTH-OBD-ADAPTERS.md). Hardware qualification of a vehicle-side protocol is a separate step.

## Reusable boundary

| Component | Ownership |
|---|---|
| Host transport | Discover and open the chosen endpoint. Read and write byte chunks, report disconnect, handle cancellation, close and release OS resources. For BLE, these operations map to the documented GATT characteristics and response notifications or indications. Socket, stream, serial or GATT callback boundaries may split or combine adapter output. |
| ELM327 command handling | One reusable component formats ASCII plus carriage return, serializes one exchange at a time, reads to `>`, bounds the response, handles echo and progress, and distinguishes adapter status and adapter response formats. It does not own vehicle-facing OBD-II decoding. |
| Diagnostic session | Integrate with [IDiagnosticSession](../../src/AudiAI.Core/Abstractions/IDiagnosticSession.cs) and reuse [DiagnosticSessionManager](../../src/AudiAI.Communication/Sessions/DiagnosticSessionManager.cs) and existing discovery contracts for selected-interface ownership. [SessionObdIIClient](../../src/AudiAI.Communication/ObdII/SessionObdIIClient.cs) already routes application OBD calls through the open session. Leave the UDS route unavailable for this milestone. |
| OBD-II handoff | Correlate responder, protocol, service, PID or requested service in a negative reply, and expected length before passing normalized bytes to [ObdResponseParser](../../src/AudiAI.Communication/ObdII/ObdResponseParser.cs). Reuse [ObdPidDecode](../../src/AudiAI.Core/ObdII/ObdPidDecode.cs) and existing read services for supported operations. The shared parser alone does not validate responder identity or the echoed request PID. |
| Test provenance | Use scripted byte chunks for ELM327 exchanges and the existing simulator for workflows and expected OBD results. Preserve the existing bridge `IsSimulated` provenance and keep ELM327 test doubles distinct from hardware evidence. The [UdsReadRoute](../../src/AudiAI.Core/Models/UdsReadRoute.cs) simulation flag is for UDS route evidence. Preserve provenance without creating a fictitious UDS route. [Bridge metadata](../../src/AudiAI.Core/Bridge/BridgeMessages.cs) · [Verification levels](../knowledge-base/hardware-validation.md) |

Use the thinnest contract that works with the selected transport. An opened endpoint needs a bounded byte read, a byte write and disposal. Keep endpoint discovery/configuration outside command handling. Budgets for the host exchange and adapter timer are distinct. After cancellation, timeout, malformed framing or disconnect, keep ownership until the outstanding response is consumed to its prompt within a bounded cleanup budget, or close and retire the connection. A later request must never consume the abandoned response. Avoid implicit replay after a partial command write and automatic switching to another endpoint.

## Host transport options

| Candidate | Windows boundary | Evidence required before selection |
|---|---|---|
| Bluetooth Classic SPP | RFCOMM service and a stream socket | Matching Serial Port service and adapter-local round-trip |
| BLE GATT | Writable command characteristic and documented response path, typically notify or indicate | Exact GATT roles and adapter-local round-trip |
| Wi-Fi TCP | TCP connection to the vendor-defined endpoint | Correct variant, documented endpoint and adapter-local round-trip |
| USB serial | Windows COM port through the existing driver | Matching device, documented serial parameters and adapter-local round-trip. Confirm driver behavior before assuming CDC. |

Use the verified documentation for the chosen Windows API. [Microsoft RFCOMM](https://learn.microsoft.com/en-us/windows/uwp/devices-sensors/send-or-receive-files-with-rfcomm) · [Microsoft GATT](https://learn.microsoft.com/windows/apps/develop/devices-sensors/gatt-client) · [Microsoft TcpClient](https://learn.microsoft.com/en-us/dotnet/api/system.net.sockets.tcpclient) · [Microsoft SerialPort](https://learn.microsoft.com/en-us/dotnet/api/system.io.ports.serialport)

## Vehicle-side ISO-TP

**Adapter-managed for the first CAN milestone.** Use the confirmed adapter's ISO 15765-4 path. `CAF1` governs formatting, and `CFC1` governs automatic Flow Control. Enable header display or otherwise require a source representation qualified for the selected adapter and route. `AT H1` changes the receive text shape even under `CAF1`. For supported multi-frame replies, the host may need to assemble and validate the lines printed by the adapter. That work is distinct from scheduling frames or sending Flow Control on the bus. If responder attribution or complete payload reconstruction is ambiguous, report the result as unverified. A configurable Flow Control reply does not establish support for arbitrary segmented transmit. [ELM327 v1.4b, pp. 12–13, 44–46](https://www.elmelectronics.com/wp-content/uploads/2016/07/ELM327DSH.pdf#page=12)

**Application-managed ISO-TP is a separate future path.** A qualified raw-CAN interface must expose the required frames, preserve addressing and support timing, filtering, sequence checking, segmentation and Flow Control end to end. Turning off `CAF` affects text and PCI handling. Turning off `CFC` disables the adapter's automatic replies. Neither change establishes the suitability of the endpoint for application-managed ISO-TP. [ELM327 reference](ELM327-REFERENCE.md#can-formatting-filtering-and-flow-control) · [ISO 15765-2](https://www.iso.org/standard/84211.html)

## Implementation order and boundaries

1. Identify the unit and qualify the host endpoint under separate approval. Keep the target vehicle, profile and responder evidence separate.
2. Build the command component against a byte-level double. Test fragmented and coalesced replies, echo, CR/LF variants, prompt, `?`, progress, timeout, cancellation, stale-response rejection, and exclusive session ownership. Keep `AT I` and the confirmed firmware's compatible configuration commands separate from vehicle-facing commands.
3. Integrate the one selected transport and enforce a small read allowlist at the transmit boundary. A candidate bench initialization can use `AT E0`, `AT L0`, `AT H1`, `AT S0`, and the documented formatting settings as applicable. Report `AT DP` / `AT DPN` as adapter state. An independently authorized vehicle test may use `AT SP 0` for automatic protocol selection when appropriate. The first read can then trigger search. Do not equate protocol reporting with an ECU reply.
4. Qualify the initial read with a valid responder, service, PID and data length. Verify wrong source, wrong service/PID, partial data, timeout, and transport error against test doubles. Unsupported operations should exit before transmission.
5. Expand only with evidence. Mode 03/07 need PID-less request serialization and service-specific results. The [current request/response model](../../src/AudiAI.Core/ObdII/ObdIIResponse.cs) and shared parser assume a PID field. ISO 15765-4 DTC handling also needs validated count and record shape. Defer those modes, multi-frame vehicle reads, OEM/VAG services, additional transports and STN extensions until separately scoped and qualified. [SAE J1979](https://saemobilus.sae.org/standards/j1979_202505-e-e-diagnostic-test-modes) · Prior diagnostics review at `b8bedfb:docs/research/T1-PROTOCOL-VALIDATION.md`, “Supported OBD requests and Mode 03”

No third-party dependency is selected. Use existing code and the selected platform API first. See the [license review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) and [R6 quality report](R6-QUALITY-REPORT.md).
