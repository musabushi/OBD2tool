---
name: diagnostic-quality-assurance
description: Validera diagnostikprotokoll, testvektorer, regressioner, simulatorer, testdubblar och bevisnivå för verifierad fordonskommunikation.
activation:
  - When adding or modifying diagnostic protocol implementations
  - When designing test strategies for transport/session/diagnostic layers
  - When reviewing test coverage for false-positive/false-negative risks
  - When validating hardware test results against verification levels
---

# diagnostic-quality-assurance (Upgraded R3)

## Activation Criteria
- Implementing new diagnostic services (OBD-II, UDS, KWP2000, TP2.0)
- Modifying transport framing (ISO-TP, TP2.0, DoIP)
- Adding or changing adapter sessions (D-PDU, J2534, Simulator)
- Reviewing test plans for hardware validation gates (T0-T8)

## Source-Backed Technical Knowledge (Verified 2026-12-13)

### Verification Levels (per `docs/knowledge-base/hardware-validation.md`)
| Level | What Can Be Proven | Appropriate Evidence |
|-------|-------------------|---------------------|
| **Parser/Domain Service** | Decoding, length, units, result status | Independent test vectors + negative cases |
| **Simulator/API Double** | Integrated workflow, filter calls, timeout, lifecycle | In-memory bridge, native test double, sanitized replay |
| **Local Installation** | PE arch, version, registry, config | Read-only metadata |
| **Adapter/Link** | Identified adapter, DLL, open link for combo | Stepwise status from approved equipment test |
| **Full Diagnostic** | Valid decoded response from target ECU | Approved test with documented profile + response origin |

### Current Test Baseline (Commit `51e8aaa`)
- **Release build**: 0 errors, 0 warnings
- **Main suite**: 452 passed
- **Host tests**: 2 projects — early exit, no real host/DLL verified
- **Auto-Scan tests**: Write outside temp copy — **must fix isolation**

### Test Double Taxonomy (Mandatory Separation)
| Double Type | Purpose | What It Validates | What It Does NOT Validate |
|-------------|---------|-------------------|---------------------------|
| **Wire Vector** | Byte-level request/response | Parser, decoder, NRC handling | Transport framing, timing, native calls |
| **Native API Double** | `PduApi` / `J2534NativeApi` | Interop signatures, struct layout, call order | Real DLL behavior, blocking, hardware |
| **Simulator** | Full ECU + transport stack | End-to-end workflow, session logic | Physical layer, adapter quirks, timing |
| **Sanitized Replay** | Captured real traffic | Regression against known good/bad | Live timing, adapter state |

### Error Classification (Must Distinguish in All Tests)
| Classification | Description | Test Requirement |
|----------------|-------------|------------------|
| **Timeout** | No response within deadline | Wire vector: no response; Simulator: delayed response |
| **TransportError** | Adapter/DLL error (cable, driver) | API double: return error code; Simulator: inject fault |
| **NegativeResponse** | ECU returned 0x7F + NRC | Wire vector: 0x7F + NRC; verify NRC meaning |
| **ResponsePending** | NRC 0x78 received | Exercise 0x78 → final response on the outstanding request, and the timeout case |
| **InvalidResponse** | Wrong service ID, length, source | Wire vector: malformed payload; verify rejection |
| **ValidEmpty** | Service-valid positive response reporting an empty result | Check the required header and any count or status fields |
| **Success** | Valid positive response with data | Wire vector: service+0x40 + expected payload |

### False-Positive Risks (Must Cover)
| Risk | Example | Test Strategy |
|------|---------|---------------|
| Wrong ECU responds | Gateway replies for engine request | Verify response source address == expected |
| Transport error masked as success | DLL returns OK but no data | Check payload length > 0 for positive response |
| NRC 0x78 treated as terminal | Pending response lost or request retransmitted | Assert one request and correlate the final result or timeout |
| Partial ISO-TP frame accepted | Missing CF, treated as complete | Verify `ReadMsgs` returns complete payload only |
| Simulator bypasses transport | Direct service call | Transport-level test double required |

## Recommended Implementation Workflows

### 1. New Service Implementation — Test-First
```csharp
// 1. Define wire vectors (positive, negative, pending, invalid)
//    Source: ISO/SAE standard + vendor documentation (not implementation)
// 2. Implement parser/decoder against wire vectors (Parser level)
// 3. Add service to simulator (Simulator level)
// 4. Add transport test double vectors (ISO-TP segmentation, FC)
// 5. Integration test with native API double (D-PDU/J2534)
// 6. Hardware test plan (requires authorization) — separate gate
```

### 2. Transport Layer Changes — Regression Matrix
| Change | Required Regression Vectors |
|--------|----------------------------|
| ISO-TP framing | FF+CF, FC variations, BS/STmin, extended addressing |
| D-PDU URID/CoP | Wrong URID and CoP, error before terminal state, cancellation completion and link reuse |
| J2534 filter | Flow control filter, mask/pattern, error on filter fail |
| DoIP routing | Vehicle ID, routing activation, diagnostic message |

### 3. Hardware Test Gate (Per `development-roadmap.md`)
| Phase | Gate | Evidence Required |
|-------|------|-------------------|
| T1 | VAS USB verification | CLL success, URID active, ECU response, cleanup |
| T2 | J2534 qualification | Channel open, filter install, valid ECU response, x86 host |
| T3 | Profile verification | Multiple independent profiles, ECU topology match |
| T4 | Service verticals | Each: negative/partial cases pass, Auto Scan isolation |

## Testing Requirements

### Unit Test Standards
- **Naming**: `MethodName_Scenario_ExpectedResult`
- **Isolation**: Each test creates own simulator/double; no shared state
- **Output**: Test artifacts in `TestContext.CurrentContext.TestDirectory` — not app data dir
- **Assertions**: Explicit — `Assert.Equal(expected, actual, "context")`

### Integration Test Standards
- **Simulator**: `SimulatedEcuUds` / `SimulatedEcuObd` — configurable responses
- **API Doubles**: `FakePduApi`, `NativePassThruApi` — verify call sequence
- **Scenarios**: Success, timeout, NRC 0x78, NRC 0x11/0x12/0x22/0x31, transport error

### Regression Test Vectors (Source-Backed)
| Vector ID | Protocol | Transport | Adapter | Scenario | Source |
|-----------|----------|-----------|---------|----------|--------|
| UDS-22-F190-POS-001 | UDS 0x22 | ISO-TP | D-PDU | Valid VIN response | ISO 14229-1 |
| UDS-22-F190-NRC11-001 | UDS 0x22 | ISO-TP | D-PDU | Service not supported | ISO 14229-1 |
| UDS-22-F190-PEND-001 | UDS 0x22 | ISO-TP | D-PDU | 0x78 → final response on same request | ISO 14229-1 |
| OBD-01-00-POS-001 | OBD 01/00 | ISO-TP | J2534 | PID support bitmap | SAE J1979 |
| KWP-1A-BLK01-POS-001 | KWP 0x1A | TP2.0 | D-PDU | Measuring block 1 | ACTIA TP2.0 ref |

## References
- `docs/knowledge-base/hardware-validation.md` — Verification levels, test methodology
- `docs/knowledge-base/diagnostic-safety.md` — Safety boundaries, read-only scope
- `docs/knowledge-base/known-issues.md` — Documented test gaps, false positives
- `docs/product/development-roadmap.md` — T0-T8 gates, hardware authorization
- `docs/research/DIAGNOSTICS-HANDOFF.md` — Test vector format, error classification
- `tests/AudiAI.Tests/` — xUnit projects, test doubles, current coverage

## Limitations
- **No hardware-in-CI** — Physical tests require separate authorized environment
- **Sanitized replay only** — No raw traffic in repo; use test vectors instead
- **Simulator ≠ Real ECU** — Timing, undocumented behaviors not reproduced
- **Test doubles verify calls, not semantics** — Native double checks P/Invoke; not DLL logic