---
name: vehicle-identification
description: Universell fordonidentifiering via VIN, chassis kod, ECU-svarsanalys och profilmatchning. Använder VCDS AutoScan.txt, OBD-II Mode 09, UDS DID 0xF190/0xF191.
activation:
  - Implementing vehicle detection from adapter connection
  - Mapping VIN/chassis to vehicle profiles
  - Designing fallback identification when auto-detect fails
  - Integrating VCDS label lookup by ECU part number
---

# vehicle-identification (New R3)

## Activation Criteria
- Building vehicle identification pipeline (adapter → VIN → profile)
- Implementing OBD-II Mode 09 / UDS 0xF190 VIN reading
- Mapping chassis codes (AutoScan.txt) to platform profiles
- Designing manual override when auto-identification fails

## Source-Backed Technical Knowledge (Verified 2026-12-13)

### Identification Methods (Priority Order)

| Method | Protocol | Data Source | Reliability | Status |
|--------|----------|-------------|-------------|--------|
| **VIN (UDS 0xF190)** | UDS/ISO-TP | ECU response | High (unique) | 🔄 Needs physical verify |
| **VIN (OBD Mode 09/0x02)** | OBD-II/ISO-TP | ECU response | High (standard) | ✅ Simulator verified |
| **ECU hardware/software identity** | Documented variant-specific identifier | ECU response | Supports part and label lookup | Separate from engine-code verification |
| **Chassis Code (AutoScan.txt)** | N/A (offline) | VCDS 338 entries | Medium (platform-level) | ✅ Parsed |
| **Gateway ECU List** | UDS 0x19/0x02 + topology | Gateway response | Medium (infers platform) | 🔄 Not implemented |

### VCDS AutoScan.txt — Chassis Code Mapping (Verified)
| Chassis | Description | Platform | ECU Addresses | Example Profiles |
|---------|-------------|----------|---------------|------------------|
| `8P` | Audi A3/S3/RS3/Cabrio (2004-2013) | PQ35 | `00` (full scan) | BGU, BSE, CAEB |
| `1K` | VW Golf/Jetta V (2004-2009) | PQ35 | `00` | BGU, BLF, BKD |
| `5K` | VW Golf/Jetta VI (2009-2013) | PQ35 | `00` | CAEB, CCZA |
| `5G` | VW Golf VII (2013+) | MQB | `00` | CJSA, CYVB, DKZA |
| `1Z` | Skoda Octavia II (2004-2013) | PQ35 | `00` | BGU, BSE |
| `5E` | Skoda Octavia III (2013-2021) | MQB | `00` | CJSA, DKZA |
| `1P` | Seat Leon (2006-2013) | PQ35 | `00` | BGU, BSE |
| `5F` | Seat Leon (2013-2020) | MQB | `00` | CJSA, DKZA |

> **Note**: Address `00` = scan all addresses. Older platforms (PQ24, PQ34) have explicit lists.

### VIN Decoding Constraints
| VIN Position | Content | Limitation |
|--------------|---------|------------|
| 1-3 (WMI) | Manufacturer | `WAU`=Audi, `WVW`=VW, `TMB`=Škoda, `VSS`=SEAT |
| 4-9 (VDS) | Manufacturer-defined attributes | Use a source for the manufacturer, market and model year |
| 10 | Model Year | `7`=2007, `8`=2008, `9`=2009, `A`=2010... |
| 11 | Plant | `K`=Osnabrück, `E`=Emden, `W`=Wolfsburg... |
| 12-17 (VIS) | Sequential | Unique per vehicle |

Identify the engine code from the installed engine marking or applicable service record, or from a variant-specific ECU definition that explicitly supplies it. Use part numbers and label matches as corroboration. For the BGU/BSE discrepancy, compare the ODIS report VIN with the chassis VIN privately and confirm the earlier test used that chassis. Preserve the match result and engine code. [T1 vehicle evidence](../../../docs/research/T1-PROTOCOL-VALIDATION.md#vehicle-identity)

### VCDS Label Lookup (Implemented)
```csharp
// AudiAI.Vehicle.VagLabelLibrary
// Input: ECU part number (from UDS 0xF191) + optional engine code
// Output: MeasuringBlockGroup[] with metadata
// Algorithm:
// 1. Exact part number match (e.g., "8P0 907 279 C")
// 2. Chassis prefix match (e.g., "8P")
// 3. Redirect chain: exact index letter > prefix
// 4. Skip encrypted .clb targets (show "krypterad — kan inte läsas")
```

### Profile Selection Logic (Target)
```csharp
record IdentificationResult(
    VehicleProfile Profile,
    IdentificationMethod Method,  // VIN, PartNumber, ChassisCode, Manual
    ConfidenceLevel Confidence,   // Verified, Documented, Assumed, Unconfirmed
    IReadOnlyList<IdentificationCandidate> Alternatives
);

record IdentificationCandidate(
    VehicleProfile Profile,
    double Score,                 // 0.0-1.0
    string Reason
);
```

## Recommended Implementation Workflows

### 1. Auto-Identification Pipeline
```csharp
// 1. Connect adapter → open session (OBD-II functional 0x7DF or profile default)
// 2. Try OBD Mode 09 PID 0x02 (VIN) — standard, works on all post-2008
// 3. If failed, try UDS 0x22 0xF190 (VIN) on known ECU addresses
// 4. If VIN obtained: decode WMI → manufacturer; lookup chassis in AutoScan.txt
// 5. If no VIN: read ECU part numbers (UDS 0xF191) → VCDS label lookup → profile
// 6. If still unknown: present chassis code list from AutoScan.txt for manual selection
```

### 2. VIN → Profile Mapping
```csharp
// VIN "WAUZZZ8P07A123456"
// WMI "WAU" → Audi
// VDS "ZZZ8P0" → chassis "8P" (positions 4-6: "8P0" → "8P")
// Year "7" → 2007
// → Match ProfileKey "audi-a3-8p-2007-*"
// → Filter by separately confirmed engine code
```

### 3. Fallback: Manual Profile Selection
```csharp
// UI: Group by Platform → Model → Engine Code
// PQ35 → Audi A3 8P → 1.6 MPI BGU / 2.0 TDI BKD / etc.
// MQB  → VW Golf 7 → 1.5 TSI CYVB / 2.0 TDI DKZA / etc.
// Show verification status per profile (Verified/Documented/Assumed)
```

## Relevant API Contracts

### Vehicle Identity (Target)
```csharp
record VehicleIdentity(
    string Vin,                    // 17 chars, sanitized for logs
    string ChassisCode,            // e.g., "8P"
    string Platform,               // e.g., "PQ35"
    int ModelYear,
    IReadOnlyList<EcuIdentity> EcuList  // From Auto Scan
);

record EcuIdentity(
    string LogicalAddress,         // "01"
    string Name,                   // "Motor"
    string PartNumber,             // From UDS 0xF191
    string SoftwareVersion,        // From UDS 0xF192
    Protocol Protocol              // UDS, KWP2000, TP2.0
);
```

### Identification Service (Target)
```csharp
interface IVehicleIdentificationService {
    Task<IdentificationResult> IdentifyAsync(IActiveLink link, CancellationToken ct);
    Task<VehicleProfile?> ResolveProfileAsync(string vin, string chassisCode, IReadOnlyList<EcuIdentity> ecus);
}
```

## Common Implementation Mistakes
| Mistake | Impact | Fix |
|---------|--------|-----|
| Assuming VIN contains engine code | Wrong profile selected | Verify installed engine code against a source that explicitly identifies it |
| Using chassis code as exact profile match | Multiple engine variants per chassis | Profile = chassis + engine code + year range |
| Not handling VIN read failure | Identification stalls | Fallback: part number → VCDS labels → manual |
| Caching identification across sessions | Wrong profile if vehicle changes | New identification per session |
| Not sanitizing VIN in logs | Privacy violation | Mask VIN: `WAUZZZ8P07A*****` in all outputs |

## Testing Requirements
- **Wire vectors**: Mode 09 PID 02 VIN response; UDS 0x22 0xF190 VIN response
- **Chassis code mapping**: AutoScan.txt 338 entries → platform/profile
- **VCDS label lookup**: Part number "8P0 907 279 C" → 71 measuring block groups
- **Fallback scenarios**: No VIN → part number lookup; no part number → manual selection
- **Negative**: Invalid VIN format, ECU not responding, gateway not routing

## References
- `docs/research/LOCAL-SOFTWARE-INVENTORY.md` — AutoScan.txt content, VCDS label parser
- `docs/research/VAG-VEHICLE-DATABASE.md` — Platform/chassis/engine mappings
- `docs/research/PROTOCOL-RESEARCH.md` — OBD-II Mode 09, UDS 0xF190/0xF191
- `docs/knowledge-base/obd2-protocols.md` — Mode 09 PID 0x02 VIN
- `docs/knowledge-base/uds-reference.md` — DID 0xF190/0xF191/0xF193
- `src/AudiAI.Vehicle/VagLabelLibrary.cs` — Implemented label lookup
- `src/AudiAI.App/ViewModels/VehicleViewModel.cs` — Current profile selection

## Limitations
- **No VIN decoding library** — Must implement WMI/VDS/VIS parsing
- **Engine code not in VIN** — Requires ECU read or manual selection
- **Pre-2008 vehicles** may not support Mode 09 VIN — need UDS/KWP fallback
- **Gateway routing required** for full ECU list — not all adapters support