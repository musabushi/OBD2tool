---
name: ecu-topology-discovery
description: Upptäck och kartlägg ECU-topologi via gateway-routing, Auto Scan och UDS-tjänster. Separera logiska adresser från fysiska CAN-ID.
activation:
  - Implementing Auto Scan across multiple ECUs
  - Mapping logical VCDS blocks to physical CAN request/response IDs
  - Discovering gateway routing and bus topology
  - Building ECU catalog per vehicle platform
---

# ecu-topology-discovery (New R3)

## Activation Criteria
- Implementing Auto Scan across address ranges
- Resolving logical VCDS block numbers to physical CAN IDs
- Discovering gateway routing for multi-bus vehicles
- Building platform-specific ECU catalogs

## Source-Backed Technical Knowledge (Verified 2026-12-13)

### Address Layers (Must Distinguish)
| Layer | Example | Scope | Source |
|-------|---------|-------|--------|
| **Logical (VCDS Block)** | "01 Motor", "19 Gateway" | User-facing, platform-specific | VCDS, AutoScan.txt |
| **Physical CAN Request** | 0x7E0 | Transport-layer source | MDF_VW.xml, UdsCatalogue.cs |
| **Physical CAN Response** | 0x7E8 | Transport-layer destination | MDF_VW.xml, UdsCatalogue.cs |
| **Functional (Broadcast)** | 0x7DF | OBD-II functional addressing | SAE J1979, ISO 15765-2 |
| **DoIP Routing** | Source/Target Address | IP-layer routing | ISO 13400 |

> **Critical**: "Logisk styrenhetsadress, diagnostiktransportens käll- och måladress samt CAN-ID hör till skilda nivåer." — `ecu-addressing.md`

### PQ35 Gateway Topology (Verified from ODIS engine.log 2026-12-13)
```
┌─────────────────────────────────────────────────────────────┐
│                    CAN Gateway (19)                         │
│              Physical Diag: 0x7F0  Logical: 0x7ED           │
├─────────────┬─────────────┬─────────────┬───────────────────┤
│  Powertrain │   Chassis   │    Body     │   Infotainment    │
│   (0x7E0)   │   (0x7E2)   │   (0x7E5)   │    (0x7E7)        │
│  Engine 01  │  ABS/ESP 03 │  Comfort 46 │   Radio 56        │
│  Trans 02   │  Steering 44│  Doors 52/62│   Nav 37          │
└─────────────┴─────────────┴─────────────┴───────────────────┘
```
- **17 KWP2000CAN20 links IDENTIFIED** in ODIS log
- Includes Engine (01, Simos_EU_IV) and Gateway (19)
- Logical addresses in status overview

### Auto Scan Address Resolution (Current Implementation)

| Current | Problem | Target |
|---------|---------|--------|
| `UdsCatalogue.cs` static list | Single address pair (0x7E0/0x7E8) | Profile-driven `EcuDefinition` list |
| `request + 8` in J2534 | Wrong for non-engine ECUs | Per-ECU physical request/response |
| D-PDU single URID | Only engine works | URID table per ECU from profile |

### Platform ECU Catalog Structure (Target)
```csharp
record PlatformEcuCatalog(
    string Platform,              // PQ35, MQB, MLB, MEB
    IReadOnlyList<EcuDefinition> Ecus
);

record EcuDefinition(
    string LogicalAddress,        // VCDS block "01"
    string Name,                  // "Motor"
    int PhysicalRequestId,        // 0x7E0
    int PhysicalResponseId,       // 0x7E8
    Protocol Protocol,            // UDS, KWP2000, TP2.0
    Bus Bus,                      // CAN1 HS, CAN2 LS, K-Line, DoIP
    GatewayRouting? Routing       // If behind gateway
);

enum Bus { Can1Hs, Can2Ls, KLine, DoIP, Ethernet }
```

### Auto Scan Algorithm (Target)
```csharp
// Input: IActiveLink, PlatformEcuCatalog (or AutoScan.txt address list)
// Output: AutoScanResult per ECU

For each EcuDefinition in catalog:
  1. Configure link for ECU's physical request/response IDs
     - D-PDU: Set URID table entry
     - J2534: Set filter for response CAN ID
  2. Send identification request (UDS 0x22 0xF190 or KWP 0x21/0x22)
  3. Classify result:
     - Success: ECU identified + part number + SW version
     - Timeout: No response (mark unreachable)
     - Negative: Service not supported (mark present but limited)
     - Wrong source: Gateway replied (log routing)
  4. Restore link to default (engine pair) after scan
```

### Gateway Routing Discovery
| Method | Protocol | Description |
|--------|----------|-------------|
| **UDS 0x22 0xF190** on 0x7F0 | UDS | Gateway VIN + part number |
| **UDS 0x19/0x02** on 0x7F0 | UDS | DTC status across all buses |
| **ReadDataByIdentifier** on functional 0x7DF | OBD/UDS | Broadcast to all ECUs |
| **TP2.0 on CAN1 HS** | KWP2000 | PQ35 engine ECUs |

## Recommended Implementation Workflows

### 1. Profile-Driven ECU Catalog Loader
```csharp
// Replace static UdsCatalogue.cs with:
// 1. Load VehicleProfile.Ecus (from profile package)
// 2. Each EcuDefinition has logical + physical IDs + protocol
// 3. AutoScanViewModel iterates catalog, not hardcoded list
// 4. Support "address 00" = iterate all catalog entries
```

### 2. Multi-ECU URID Table (D-PDU)
```csharp
// Current: Single URID pair (0x7E0/0x7E8)
// Target: Build URID table from profile.Ecus
// Each entry: UrID = index, RequestId = Ecu.PhysicalRequestId, ResponseId = Ecu.PhysicalResponseId
// Set via PDUSetUniqueRespIdTable while link offline
// Activate on PDUConnect
```

### 3. Multi-Channel J2534
```csharp
// Current: Single channel with request+8
// Target: Per-ECU channel or filter management
// Option A: PassThruConnect per ECU (clean but slow)
// Option B: Single channel + dynamic filter per request (complex)
// Option C: Functional 0x7DF channel + physical per ECU
```

## Relevant API Contracts

### ECU Topology (Target)
```csharp
record EcuTopology(
    string Platform,
    IReadOnlyList<EcuNode> Nodes,
    GatewayNode Gateway
);

record EcuNode(
    string LogicalAddress,
    string Name,
    int PhysicalRequestId,
    int PhysicalResponseId,
    Protocol Protocol,
    Bus Bus,
    bool IsGateway
);

record GatewayNode(
    int PhysicalDiagRequest,      // 0x7F0
    int PhysicalDiagResponse,     // 0x7F0
    IReadOnlyList<Route> Routes
);

record Route(
    int LogicalAddress,
    int PhysicalRequestId,
    int PhysicalResponseId,
    Bus Bus
);
```

### Auto Scan Result (Target)
```csharp
record AutoScanResult(
    EcuDefinition Definition,
    ScanStatus Status,        // Responding, Timeout, Negative, WrongSource
    EcuIdentity? Identity,    // If responding: part number, SW version, VIN
    TimeSpan Duration,
    string? ErrorDetail
);

enum ScanStatus { Responding, Timeout, Negative, WrongSource, Error }
```

## Common Implementation Mistakes
| Mistake | Impact | Fix |
|---------|--------|-----|
| Single address pair for all ECUs | Only engine ECU works | Per-ECU physical request/response from profile |
| `request + 8` for response ID | Wrong on multi-ECU buses | Use `EcuDefinition.PhysicalResponseId` |
| Not restoring link after scan | Subsequent ops use wrong address | Save/restore URID table or channel config |
| Scanning functional 0x7DF only | Cannot identify individual ECUs | Physical addressing per ECU |
| Assuming gateway at fixed address | Varies by platform | Gateway address from profile (0x7ED/0x7F0 for PQ35) |

## Testing Requirements
- **Wire vectors**: Multi-ECU scan with mixed success/timeout/negative
- **D-PDU**: URID table with 5+ entries; verify CoP+URID correlation per ECU
- **J2534**: Filter per ECU; verify complete payload (not START_OF_MESSAGE)
- **Gateway routing**: Simulated gateway responding for multiple logical addresses
- **Regression**: Auto Scan isolation (temp directory), no cross-test contamination

## References
- `docs/research/LOCAL-SOFTWARE-INVENTORY.md` — ODIS log gateway topology, MDF resources
- `docs/research/VAG-VEHICLE-DATABASE.md` — Platform ECU maps, gateway topology
- `docs/research/PROTOCOL-RESEARCH.md` — Address layers, functional vs physical
- `docs/knowledge-base/ecu-addressing.md` — Address layer separation
- `docs/knowledge-base/kwp2000-reference.md` — ODIS log 17 KWP2000CAN20 links
- `src/AudiAI.Vehicle/UdsCatalogue.cs` — Current static catalog (to replace)
- `src/AudiAI.Communication/Sessions/Vas6154PduSession.cs` — D-PDU URID handling
- `src/AudiAI.Communication/Sessions/J2534DiagnosticSession.cs` — J2534 channel/filter

## Limitations
- **No DoIP topology** — Not implemented; requires vehicle ID + routing activation
- **No K-Line topology** — Legacy; separate investigation
- **Gateway routing dynamic** — May vary by vehicle configuration; discover at runtime
- **Resource IDs not portable** — D-PDU resource IDs from MDF; read at runtime