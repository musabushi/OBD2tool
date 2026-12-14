---
name: vag-diagnostics
description: Analysera VAG-diagnostik för Audi, Volkswagen, Seat och Škoda när arbetet gäller OBD-II, UDS, KWP2000, fordonstopologi, ECU-adresser, DTC, DID eller Measuring Values.
activation:
  - Tasks involving VAG-specific diagnostic protocols, ECU addressing, measuring values, or vehicle topology
  - When working with VCDS label data, AutoScan.txt, or ODIS session references
  - When implementing or reviewing UDS/KWP2000/OBD-II services for VAG vehicles
---

# vag-diagnostics (Upgraded R3)

## Activation Criteria
- Working with VAG vehicle profiles (PQ35, MQB, MLB, MEB, PPE platforms)
- Implementing OBD-II (Modes 01, 02, 03, 07, 09), UDS (0x22, 0x19), or KWP2000 (0x10, 0x1A, 0x21, 0x22) services
- Parsing VCDS .lbl/.clb files or AutoScan.txt for ECU/measuring block data
- Mapping logical VCDS block numbers to physical CAN request/response IDs

## Source-Backed Technical Knowledge (Verified 2026-12-13)

### VCDS Data Sources (Read-Only)
| Source | Location | Content | Parser Status |
|--------|----------|---------|---------------|
| AutoScan.txt | `C:\Ross-Tech\VCDS\AutoScan.txt` | 338 lines: chassis code → description → ECU addresses | ✅ Manual reference |
| .lbl files | `C:\Ross-Tech\VCDS\Labels\` | 1,189 files: measuring block groups, fields, text ranges | ✅ `VagLabelFileParser` + `VagLabelLibrary` implemented |
| .clb files | Same directory | 1,818 files: encrypted adaptation/coding | ❌ Not readable (encrypted) |

### PQ35 Platform (A3 8P BGU Baseline) — Verified
| Logical Block | Physical Req | Physical Resp | Protocol | Source |
|---------------|--------------|---------------|----------|--------|
| 01 Engine | 0x7E0 | 0x7E8 | KWP2000/TP2.0 | ODIS engine.log 2026-12-13 |
| 19 Gateway | 0x7ED / 0x7F0 | 0x7ED / 0x7F0 | UDS | ODIS engine.log 2026-12-13 |
| 03 ABS | 0x7E2 | 0x7E2+8 | UDS | UdsCatalogue.cs (unverified) |
| 15 Airbag | 0x7F1 | 0x7F1+8 | UDS | UdsCatalogue.cs (unverified) |
| 17 Cluster | 0x7F2 | 0x7F2+8 | UDS | UdsCatalogue.cs (unverified) |

> **Note**: Address `00` in AutoScan.txt means "full scan all addresses" for PQ35/MQB.

### VAG Measuring Values — Constraints
- `.lbl` files provide **metadata only**: group number, field names, component refs, text ranges
- **No scaling formulas** in .lbl — VCDS applies scaling internally
- Never guess byte-to-value formulas; verify on vehicle with known values

### Protocol Separation (Mandatory)
| Layer | Protocols | Ownership |
|-------|-----------|-----------|
| Transport | CAN (ISO-TP), K-Line, DoIP | Adapter/Communication |
| Diagnostic | UDS (ISO 14229), KWP2000 (ISO 14230), OBD-II (SAE J1979) | Communication/Core |
| VAG-Specific | TP2.0 (MSP_VW2000LP_on_TP20), TP1.6, Measuring Blocks | Vehicle/Profiles |

## Recommended Implementation Workflows

### 1. Vehicle Profile → ECU Address Resolution
```csharp
// Input: VehicleProfile (platform, engine code, model year)
// Output: List<EcuDefinition> with physical request/response IDs
// Source: AutoScan.txt chassis code + VCDS label redirects by part number
```

### 2. Measuring Block Lookup
```csharp
// Input: ECU part number (from Mode 09 / UDS 0xF191) + engine code
// Output: Measuring block groups with field metadata
// Implementation: VagLabelLibrary.Lookup(partNumber, engineCode)
// Verified: 8P0 907 279 C → Highend file selected over Basis
```

### 3. Service Implementation Priority
| Protocol | Services | Status | Blocker |
|----------|----------|--------|---------|
| OBD-II | 01, 02, 03, 07, 09 | ✅ Simulator | Physical verification |
| UDS | 0x22, 0x19/0x02 | ✅ Simulator | Physical verification, NRC 0x78 |
| KWP2000/TP2.0 | 0x10, 0x1A, 0x21, 0x22 | 🔄 Probe only | Init sequence, block transfer |

## Relevant API Contracts

### Vehicle Profile (Target)
```csharp
record VehicleProfile(
    string ProfileKey,
    string Platform,           // PQ35, MQB, MLB, MEB, PPE
    int ModelYearStart,
    int ModelYearEnd,
    IReadOnlyList<EngineVariant> Engines,
    IReadOnlyList<EcuDefinition> Ecus
);

record EcuDefinition(
    string LogicalAddress,     // VCDS block "01"
    int PhysicalRequestId,     // 0x7E0
    int PhysicalResponseId,    // 0x7E8
    Protocol Protocol,         // UDS, KWP2000, TP2.0
    IReadOnlyList<MeasuringBlock> MeasuringBlocks
);
```

### VCDS Label Library (Implemented)
```csharp
// AudiAI.Vehicle.VagLabelLibrary
// - Indexes Labels\ directory on demand
// - Lookup(partNumber, engineCode) → MeasuringBlockGroup[]
// - Follows REDIRECT chains (exact index letter > prefix)
// - Caches in memory; skips encrypted .clb/.crd
```

## Common Implementation Mistakes
| Mistake | Impact | Fix |
|---------|--------|-----|
| Using `request + 8` for response CAN ID | Wrong ECU addressed on multi-ECU buses | Use profile-defined physical request/response pairs |
| Assuming .lbl contains scaling formulas | Incorrect physical values displayed | Never guess; verify on vehicle or use VCDS as reference |
| Treating VCDS block number as CAN ID | Address mismatch | Map via `UdsCatalogue` or profile `EcuDefinition` |
| Mixing generic OBD and VAG-specific DIDs | Wrong data interpretation | Keep separate origin: generic OBD / standard UDS / VAG-specific |

## Testing Requirements
- Unit: `VagLabelFileParserTests` — parse .lbl format, REDIRECT handling, cycle detection
- Unit: `VagLabelLibraryTests` — index building, part number lookup, engine code filtering
- Integration: `AutoScanViewModelTests` — chassis code → ECU address list mapping
- Regression: Test vectors for known part numbers (e.g., 8P0 907 279 C → 71 groups)

## References
- `docs/research/LOCAL-SOFTWARE-INVENTORY.md` — VCDS installation details
- `docs/research/VAG-VEHICLE-DATABASE.md` — Platform/engine/ECU mappings
- `docs/research/PROTOCOL-RESEARCH.md` — KWP2000/TP2.0, UDS, OBD-II specs
- `docs/knowledge-base/kwp2000-reference.md` — TP2.0 init sequence from ODIS log
- `docs/VCDS-LABEL-DATA.md` — Label format specification
- `src/AudiAI.Vehicle/VagLabelLibrary.cs` — Implemented parser

## Limitations
- **No VIN decoding** — VIN must be read from ECU (Mode 09 / UDS 0xF190)
- **No .clb decryption** — Adaptation/coding requires VCDS or licensed ODX
- **AutoScan.txt address `00`** means full scan; not a specific ECU address
- **Unverified ECU addresses** in `UdsCatalogue.cs` marked "Vanlig VAG-adress – verifieras mot bilen"