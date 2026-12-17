---
name: j2534-passthru
description: Granska SAE J2534, MongoosePro JLR, PassThru API, flow-control-filter, skillnaden mellan CAN och ISO15765 samt native DLL eller x86/x64-värd.
activation:
  - Tasks involving J2534 PassThru API, MongoosePro JLR, or generic J2534 devices
  - When debugging channel setup, message filtering, ISO-TP framing, or x86 host communication
  - When implementing or reviewing J2534 diagnostic sessions
---

# j2534-passthru (Upgraded R3)

## Activation Criteria
- Working with SAE J2534 PassThru API (any compliant device)
- Specifically: MongoosePro JLR (`monpj432.dll` v1.1.16.0 x86)
- Implementing channel management, message filtering, or ISO-TP on J2534
- Debugging x86 host process (`AudiAI.J2534Host`) communication

## Source-Backed Technical Knowledge (Verified 2026-12-13)

### MongoosePro JLR Installation
| Property | Value |
|----------|-------|
| DLL | `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll` |
| Version | 1.1.16.0 (FileVersion & ProductVersion) |
| Architecture | x86 (32-bit) |
| File Date | 2014-06-10 |
| Driver Files (x64) | `C:\Program Files\Drew Technologies, Inc\J2534\MongoosePro JLR\` (dtmonpro.sys, .inf, .cat, WdfCoInstaller01009.dll) |

### J2534 Registration (Registry Verified)
```
HKLM\SOFTWARE\WOW6432Node\OpenPort 2.0 J2534 Drivers
  FunctionLibrary = C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll
  ConfigApplication = C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\MPConfigApp.exe
  DebugServerPath = C:\SPX\j2534d.exe
```
> **Note**: Not registered under standard `HKLM\SOFTWARE\SAE\J2534` — uses Drew Technologies OpenPort 2.0 installer.

### Additional J2534 Provider Found
| Provider | DLL | Version | Architecture |
|----------|-----|---------|--------------|
| AlfaOBD J2534-Sharp | `C:\Program Files (x86)\AlfaOBD\J2534-Sharp.dll` | 1.0.0.0 | MSIL (x64) |

### J2534 ISO-TP Implementation (Verified in Code)
| Aspect | Behavior |
|--------|----------|
| **Connect Protocol** | `ISO15765` (CAN ISO-TP) |
| **Request Format** | `PASSTHRU_MSG.Data` = 4-byte CAN ID (network byte order) + payload |
| **Response** | Driver reassembles ISO-TP frames; returns complete payload |
| **Filter** | Mask/pattern on CAN ID + Flow Control filter (separate `START_MSG_FILTER`) |
| **ExtraDataIndex** | = `DataSize` when no extra data |
| **STmin Handling** | By driver (not application) |
| **Tx/Rx CAN IDs** | The transmit message carries an API CAN-ID header. The flow-control filter binds expected ECU response and tester flow-control IDs. `PassThruConnect` selects protocol, flags and bitrate. |

### Current Implementation (Verified)
| Component | Status |
|-----------|--------|
| `J2534NativeApi` | P/Invoke signatures for PassThruOpen/Close/Connect/Disconnect/ReadMsgs/WriteMsgs/StartMsgFilter/StopMsgFilter/GetLastError/Ioctl |
| `J2534DiagnosticSession` | Channel management, filter setup, request/response |
| `IsoTpFraming` | Tested with test doubles; 11-bit normal addressing |
| `J2534Host` | x86 process loading `monpj432.dll` via IPC |

### Known Issues (Verified)
| Issue | Source | Status |
|-------|--------|--------|
| `request + 8` hardcoded for response CAN ID | `ecu-addressing.md`, `j2534-reference.md` | **Unfixed** — use profile address pairs |
| Filter failure not cached; channel close attempted | `j2534-reference.md` | Verified behavior |
| `ERR_DEVICE_NOT_CONNECTED` in later logs | Historical logs | Unconfirmed with current hardware |
| No standard SAE J2534 registry key | Registry inspection | Uses OpenPort 2.0 path |

## Recommended Implementation Workflows

### 1. Channel Setup (Correct Order)
```csharp
// 1. Load the selected driver's DLL, then call PassThruOpen → device handle
// 2. PassThruConnect(device, ISO15765, flags, bitrate, &channelId)
// 3. PassThruStartMsgFilter(channel, FLOW_CONTROL_FILTER, mask, pattern, flowControl, &filterId)
// 4. WriteMsgs → Data = [4-byte CAN ID (net order)] + payload
// 5. ReadMsgs → Returns complete reassembled payload (not START_OF_MESSAGE)
// 6. StopMsgFilter → StopMsgFilter
// 7. PassThruDisconnect → PassThruClose
```

### 2. Message Filtering (Critical)
```csharp
// Flow Control Filter (required for ISO-TP):
// Use the address mask, expected ECU response ID and physical tester flow-control ID.
// Keep CAN header encoding, address flags and mask consistent with the channel contract.
// Without this: Driver may not reassemble multi-frame responses
```

### 3. Address Pair per ECU (Fix for `request + 8`)
```csharp
// Current bug: responseId = requestId + 8
// Correct: Use vehicle profile EcuDefinition.PhysicalRequestId / PhysicalResponseId
// Each ECU gets its own channel or URID-equivalent filter
// Qualify functional addressing separately, with explicit correlation for each responder.
```

## Relevant API Contracts

### Current Implementation
```csharp
// AudiAI.Communication.J2534.J2534NativeApi — P/Invoke
// AudiAI.Communication.J2534.J2534NativeAbi — struct layouts
// AudiAI.Communication.Sessions.J2534DiagnosticSession — session
// AudiAI.J2534Host.Program — x86 host process
```

### Target Contract (per adapter-architecture.md)
```csharp
interface IActiveLink {
    Task<LinkResult> ExchangeAsync(DiagnosticRequest request, Deadline deadline, CancellationToken ct);
    Task CloseAsync();
}

record J2534LinkSpec(
    string DllPath,                    // e.g., monpj432.dll
    int ProtocolId,                    // ISO15765 = 0x04
    int TxCanId,                       // Physical request (e.g., 0x7E0)
    int RxCanId,                       // Physical response (e.g., 0x7E8)
    bool UseExtendedAddressing,        // 11-bit vs 29-bit
    FilterConfig FlowControlFilter     // Mask, pattern, FC filter
);
```

## Common Implementation Mistakes
| Mistake | Impact | Fix |
|---------|--------|-----|
| `responseId = requestId + 8` | Wrong ECU addressed on multi-ECU buses | Use profile-defined physical request/response pairs |
| Missing Flow Control Filter | Multi-frame responses not reassembled | Always install `ISO15765_FLOW_CONTROL_FILTER` |
| Not verifying `ReadMsgs` returns complete payload | Processes `START_OF_MESSAGE` as data | Check `RxStatus` == 0; payload complete |
| Assuming x64 DLL | `monpj432.dll` is x86 only | Host in x86 process (`AudiAI.J2534Host`) |
| Not cleaning up filter on error | Filter leak, subsequent ops fail | `StopMsgFilter` in `finally` block |
| Using SAE J2534 registry key | Not present for MongoosePro | Use OpenPort 2.0 registry path |

## Testing Requirements
- Unit: `J2534NativeApiTests` — P/Invoke signatures, struct layout, ISO-TP framing
- Unit: `IsoTpFramingTests` — segmentation/reassembly, FC handling, addressing modes
- Integration: `J2534DiagnosticSessionTests` — channel lifecycle, filter install/remove, error paths
- Test Double: `NativePassThruApi` — simulates PassThru API for offline testing
- Regression: Test vectors for `request + 8` fix, filter error handling, timeout classification
- Hardware: Requires MongoosePro JLR + authorized vehicle — not run in CI

## References
- `docs/research/LOCAL-SOFTWARE-INVENTORY.md` — MongoosePro paths, registry, DLL details
- `docs/research/PROTOCOL-RESEARCH.md` — J2534 ISO-TP implementation details
- `docs/knowledge-base/j2534-reference.md` — API reference, flow control filter, framing
- `src/AudiAI.Communication/J2534/J2534NativeApi.cs` — P/Invoke definitions
- `src/AudiAI.Communication/J2534/J2534NativeAbi.cs` — Struct layouts
- `src/AudiAI.Communication/Sessions/J2534DiagnosticSession.cs` — Session logic
- `src/AudiAI.J2534Host/Program.cs` — x86 host entry point

## Limitations
- **No physical hardware verification** in current environment — `ERR_DEVICE_NOT_CONNECTED` in logs
- **x86 host required** — `monpj432.dll` is 32-bit; IPC adds latency
- **No standard J2534 registry** — device discovery via OpenPort 2.0 path only
- **Single address pair per channel** — multi-ECU requires multiple channels or filter management
- **Driver-managed ISO-TP** — app cannot control segmentation/FC timing directly