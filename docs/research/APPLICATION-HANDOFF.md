# Application Agent Handoff

Findings and requirements for the UI/application implementation agent.

---

## User Workflows (from Product Vision)

### Primary Flows

| Flow | Description | Key Screens |
|------|-------------|-------------|
| **Vehicle Identification** | Connect adapter → Detect vehicle → Select profile | HardwareView → VehicleView |
| **Auto Scan** | Scan all ECUs → Show status tree | AutoScanView |
| **Live Data** | Select ECU → Choose PIDs/Measuring Values → Graph/Grid | LiveDataView |
| **DTCs** | Read confirmed/pending → Show with status → Freeze Frame | DiagnosticsView |
| **Readiness** | OBD monitors status | ReadinessView |
| **ECU Identification** | VIN, HW/SW versions, System name | ControlUnitsView |
| **Reports** | Save session → Export PDF → History | ReportsView |
| **AI Mechanic** | Explain findings → Suggest checks → Hypotheses | AiMechanicView |

### Adapter/Transport Selection

- **Must be visible and changeable** at any time (per product principle #2)
- Show: Adapter model, Connection type (USB/RNDIS/DoIP), Protocol, DLL version
- Allow: Switch adapter mid-session (ends current session, starts new)

---

## Verified Vehicle Profile Data Sources

### VCDS AutoScan.txt (338 lines, verified 2026-12-13)

| Chassis Code | Description | ECU Addresses |
|--------------|-------------|---------------|
| `8P` | Audi A3/S3/RS3/Cabrio (2004 > 2013) | `00` (full scan) |
| `1K` | VW Golf/Jetta V (2004 > 2009) | `00` |
| `5K` | VW Golf/Jetta VI (2009 > 2013) | `00` |
| `5G` | VW Golf/Jetta VII (2013 >) | `00` |
| `1Z` | Skoda Octavia II (2004 > 2013) | `00` |
| `5E` | Skoda Octavia III (2013 > 2021) | `00` |
| `1P` | Seat Leon (2006 > 2013) | `00` |
| `5F` | Seat Leon (2013 > 2020) | `00` |

> **Note**: Address `00` means "scan all addresses" — used for PQ35/MQB platforms. Older platforms (PQ24, PQ34) have explicit address lists.

### Vehicle Identification Pipeline (R4-14)

```
1. Connect adapter → open session (OBD-II functional 0x7DF or profile default)
2. Try OBD Mode 09 PID 0x02 (VIN) — standard, works on all post-2008
3. If failed, try UDS 0x22 0xF190 (VIN) on known ECU addresses
4. VIN decode: WMI→manufacturer, VDS pos 4-6→chassis (e.g., "8P0"→"8P")
5. If no VIN: read ECU part numbers (UDS 0xF191) → VCDS label lookup → profile
6. Fallback: present chassis code list from AutoScan.txt for manual selection
```

### VIN Decoding Constraints (Verified)
| VIN Position | Content | VAG Specifics |
|--------------|---------|---------------|
| 1-3 (WMI) | Manufacturer | `WAU`=Audi, `WVW`=VW, `TMB`=Škoda, `VSS`=SEAT |
| 4-9 (VDS) | Model/body/engine/restraint | Pos 4-6 = chassis code (e.g., "8P0"→"8P") |
| 10 | Model year | `7`=2007, `8`=2008, `9`=2009, `A`=2010... |
| 11 | Assembly plant | `K`=Osnabrück, `E`=Emden, `W`=Wolfsburg... |
| 12-17 (VIS) | Sequential number | Unique per vehicle |

> **Critical**: Engine code (BGU, CAEB, CJSA, etc.) **NOT in VIN**. Must read from ECU via UDS 0xF191/0xF193 or KWP 0x21/0x22.

### SAE Standards Licensing Note
> **SAE J1979 (OBD-II) and SAE J2012 (DTC format) are copyrighted standards**. Implementation is free, but **standard text cannot be redistributed**. Purchase from SAE International for reference. DiagCore implements from standards knowledge; does not bundle SAE PDFs.

### VCDS Label Files (1,189 .lbl, 1,818 .clb verified 2026-12-13)

| Format | Readable | Content |
|--------|----------|---------|
| `.lbl` | ✅ Yes | Measuring block definitions, group names, field names, text ranges |
| `.clb` | ❌ No (encrypted) | Adaptation/coding definitions — require VCDS to decode |
| `.crd` | ❌ No (encrypted) | Coding descriptions |

**Implemented**: `VagLabelFileParser` + `VagLabelLibrary` in `AudiAI.Vehicle` — reads .lbl, follows REDIRECT chains, caches in memory.

**Path**: `C:\Ross-Tech\VCDS\Labels\` (configurable via `VcdsLabelsPath` in settings.json)

### VAG Platform / Engine Code Mapping (from VAG-VEHICLE-DATABASE.md)

| Platform | Brands | Example Models | Engine Codes | Gateway |
|----------|--------|----------------|--------------|---------|
| **PQ35** | Audi, VW, Škoda, SEAT | A3 8P, Golf 5/6, Octavia 1Z/5E, Leon 1P/5F | BGU, BSE, BLF, CAEB, CCZA | CAN Gateway (19) @ 0x7ED/0x7F0 |
| **MQB** | All | A3 8V, Golf 7/8, Octavia 5E, Leon 5F | CJSA, CYVB, DKZA | Central GW (19) |
| **MLB** | Audi, VW, Porsche | A4 B8/B9, Q5, Q7 | — | Central GW (19) |
| **MEB** | VW, Audi, Škoda, SEAT, CUPRA | ID.3/4, Q4 e-tron, Enyaq | — | ICCU + GW |

---

## Vehicle Profile System

### Current: Static Profiles (AudiAI.Vehicle)

```csharp
// AudiA3_8P_Bgu.cs — catalog profile (not physically verified)
ProfileKey = "audi-a3-8p-2007-bgu"
Manufacturer = "Audi"
Model = "A3 8P"
Platform = "PQ35"
ModelYear = 2007
Engine = "1.6 MPI"
EngineCode = "BGU"
```

```csharp
// AudiA3_8P_Bse.cs — physically verified TP2.0 profile (checkpoint e0ed0b4)
ProfileKey = "audi-a3-8p-2007-bse"
Manufacturer = "Audi"
Model = "A3 8P"
Platform = "PQ35"
ModelYear = 2007
Engine = "1.6 MPI"
EngineCode = "BSE"
```
**Critical**: BSE ≠ BGU — different ECU variant (SIMOS71 vs BGU's variant), different KWP2000/TP2.0 service applicability. The BSE profile is based on physical verification; BGU remains a catalog profile.

### Required: Dynamic Profile Loader

| Feature | Current | Needed | Source |
|---------|---------|--------|--------|
| **Profile Discovery** | Hardcoded static classes | Scan `AudiAI.Vehicle` assembly + external packages | — |
| **Versioning** | None | Semantic version per profile (profile + data) | — |
| **Platform Grouping** | None | Group by platform (PQ35, MQB, MLB, MEB) | VAG-VEHICLE-DATABASE.md |
| **Engine Code Variants** | Single per profile | Multiple engine codes per platform profile | AutoScan.txt + VCDS labels |
| **User Override** | None | Manual profile selection when auto-detect fails | — |
| **Profile Metadata** | Minimal | Source, verification level, supported services, known gaps | Per knowledge-base confidence levels |

### Profile Data Structure (Target)

```csharp
record VehicleProfile(
    string ProfileKey,
    string Manufacturer,
    string Model,
    string Platform,
    int ModelYearStart,
    int ModelYearEnd,
    IReadOnlyList<EngineVariant> Engines,
    IReadOnlyList<EcuDefinition> Ecus,
    IReadOnlyList<SupportedService> Services,
    ProfileMetadata Metadata
);

record EngineVariant(string Code, string Displacement, string FuelType, string EcuVariant);

record EcuDefinition(
    string LogicalAddress,      // VCDS block "01"
    int PhysicalRequestId,      // 0x7E0
    int PhysicalResponseId,     // 0x7E8
    Protocol Protocol,          // UDS, KWP2000, TP2.0
    IReadOnlyList<SupportedDid> Dids,
    IReadOnlyList<MeasuringBlock> MeasuringBlocks
);
```

---

## VAG Gateway Identification (R4-13)

### Gateway by Platform (Verified)
| Platform | Gateway ECU | Physical Diag | Logical Diag | Buses |
|----------|-------------|---------------|--------------|-------|
| PQ35 | CAN Gateway (19) | 0x7F0 | 0x7ED | CAN1 HS (6/14), CAN2 LS (8/9), K-Line (7) |
| MQB | Central Gateway (19) | 0x7F0 | 0x7E0-0x7EF | CAN1 HS, CAN2 LS, CAN3, Ethernet |
| MLB | Central Gateway (19) | 0x7F0 | 0x7E0-0x7EF | CAN-FD, Ethernet, FlexRay |
| MEB | ICCU + Central GW | DoIP | DoIP routing | Ethernet backbone, CAN-FD |

### ECU Discovery for UI
1. **Auto Scan**: Iterate logical addresses via gateway (0x7F0) or functional (0x7DF)
2. **Gateway routing**: Read UDS 0x22 on 0x7F0 for routed ECU list
3. **Part number lookup**: After ECU identification, use part number → VCDS labels
4. **Profile match**: VIN/chassis + engine code → profile selection

---

## C#/.NET Automotive Library Integration (R4-15)

### MIT/Apache Licensed (Free to Adapt) — **Status Unverified**
| Library | Claimed Source | Claimed License | Claimed Stars | Status | Notes |
|---------|----------------|-----------------|---------------|--------|-------|
| **ISO-TP.NET** | GitHub: erikwelle/ISO-TP.NET | MIT | ~50★ | **Unverified** | Repo existence/license not independently confirmed |
| **UDS.NET** | GitHub: roboteyes/UDS.NET | MIT | ~30★ | **Unverified** | Repo existence/license not independently confirmed |
| **OBD.NET** | GitHub: matthewhall/OBD.NET | MIT | ~20★ | **Unverified** | Repo existence/license not independently confirmed |
| **DotNet.CAN** | NuGet: DotNet.CAN | MIT | — | **Unverified** | Generic CAN abstraction |

### Recommended Integration
1. **Port python-can-isotp (MIT, active)** → `AudiAI.Communication.Transport.IsoTp` — more complete than existing .NET libs
2. **Port python-udsoncan (MIT, active)** → `AudiAI.Communication.Uds.Services` — comprehensive UDS services
3. **Extend the existing OBD-II PID decoder** with standards-backed definitions and independent test vectors.
4. **Use existing .NET libs** for hardware-specific CAN (PCAN, Vector, Kvaser)

> **Gap**: No **verified** pure .NET ISO-TP/UDS/KWP2000 stack with active maintenance. **Recommendation**: Port MIT Python libs to C#. Do not rely on unverified C# libraries.

---

## Session State Visualization

### Connection Status (Always Visible)

| Element | States | Source |
|---------|--------|--------|
| **Adapter** | Disconnected / Connected / Error | `IAdapterProvider` |
| **Link** | Closed / Opening / Open / Closing | `IActiveLink` |
| **Protocol** | Negotiating / Active / Error | Session |
| **ECU** | Unknown / Identified / Responding / Timeout | Last operation |
| **Battery** | Voltage (if available) | OBD PID 0x42 or UDS DID |

### Operation Status (Per Request)

| Status | Icon | Meaning |
|--------|------|---------|
| **Pending** | ⏳ | Sent, awaiting response |
| **Success** | ✅ | Valid positive response |
| **Empty** | ⭕ | Valid response, no data |
| **PendingRetry** | 🔄 | NRC 0x78, retrying |
| **Negative** | ❌ | NRC (show code + meaning) |
| **Timeout** | ⏱️ | No response |
| **TransportError** | 🔌 | Adapter/link failure |
| **Invalid** | ⚠️ | Malformed response |

### Auto Scan Results

| ECU | Status | Details |
|-----|--------|---------|
| 01 Engine | ✅ Responding | UDS, SW: 03C906018B |
| 03 ABS | ⏱️ Timeout | No response at 0x7E2 |
| 19 Gateway | ✅ Responding | UDS, routes 15 ECUs |
| 15 Airbag | ❌ NRC 0x11 | Service not supported |

---

## Report & Export Requirements

### Session Data Model (Frozen at Save)

```csharp
record DiagnosticSession(
    Guid SessionId,
    DateTime StartedAt,
    DateTime? CompletedAt,
    VehicleIdentity Vehicle,        // Profile + detected VIN + ECU list
    AdapterIdentity Adapter,        // Model, connection, DLL version
    IReadOnlyList<OperationRecord> Operations,
    SessionStatus FinalStatus
);

record OperationRecord(
    DateTime Timestamp,
    OperationContext Context,       // ECU, protocol, transport
    DiagnosticRequest Request,
    OperationResult Result,         // Status + Response + Error
    TimeSpan Duration
);
```

### Export Formats

| Format | Use Case | Content |
|--------|----------|---------|
| **Internal (SQLite)** | History, reopen, AI analysis | Full session record |
| **PDF Report** | Workshop handover, customer | Summary + DTCs + Live Data + Graphs |
| **JSON** | External tools, AI sanitization | Sanitized (no VIN/serial in shared) |
| **CSV** | Live data import to Excel | Timestamped measurements |

### PDF Report Sections

1. **Header**: Vehicle, Adapter, Date/Time, Session ID
2. **Vehicle Identity**: VIN, Profile, Detected ECUs
3. **Auto Scan**: ECU tree with status
4. **DTCs**: All codes with status, freeze frame refs
5. **Live Data**: Selected PIDs/MVs with graphs
6. **Readiness**: Monitor status
7. **ECU Identification**: VIN, HW/SW versions per ECU
8. **Notes**: User annotations, AI hypotheses

---

## AI Mechanic Integration

### Data Contract (Sanitized)

```csharp
record AiObservation(
    string EcuLogicalAddress,
    string EcuName,
    string Protocol,
    IReadOnlyList<DtcObservation> Dtcs,
    IReadOnlyList<MeasurementObservation> Measurements,
    IReadOnlyList<IdentificationObservation> Identifications,
    SessionMetadata Metadata    // No VIN, no serial
);

record DtcObservation(string Code, string Description, DtcStatus Status, FreezeFrameRef? FreezeFrame);

record MeasurementObservation(string Name, double Value, string Unit, DateTime Timestamp, bool InRange);

record IdentificationObservation(string Did, string Name, string Value);
```

### AI Capabilities (Per Product Vision)

| Capability | Input | Output |
|------------|-------|--------|
| **Explain DTC** | DTC code + context | Plain-language explanation + common causes |
| **Suggest Checks** | DTC + live data | Prioritized test steps (measure, inspect, actuate) |
| **Alternative Hypotheses** | Symptom set | Ranked alternative root causes |
| **Correlate Measurements** | Live data history | Anomaly detection, trend analysis |
| **Guided Workflow** | Current state | Next best action |

### AI Provider Abstraction

```csharp
interface IAiMechanic {
    Task<AiAnalysis> AnalyzeAsync(AiObservation observation, CancellationToken ct);
    Task<AiAnalysis> RefineAsync(AiAnalysis previous, UserFeedback feedback, CancellationToken ct);
}

// Implementations:
// - RuleBasedAiMechanic (offline, always works)
// - OpenAiCompatibleAiMechanic (optional, requires API key)
```

---

## UI/UX Requirements (from `ui-ux-design-system.md`)

### Theming

- **Two themes**: Light / Dark (system-aware + manual toggle)
- **Design system**: Custom (Hallmark-inspired), not generic WPF
- **Localization**: Swedish + English (resource files)

### Window Sizes (Verified Targets)

| Size | Width x Height | DPI |
|------|----------------|-----|
| **Minimum** | 1200 x 800 | 96, 120, 144 |
| **Standard** | 1600 x 1000 | 96, 120, 144 |
| **Wide** | 1920 x 1080 | 96, 120, 144 |

### Navigation

- **Sidebar**: Persistent, collapsible
- **Tabs**: Per-vehicle sessions
- **Breadcrumbs**: Vehicle → Session → Operation

### Accessibility

- Keyboard navigation (Tab, Arrow, Enter, Esc)
- Screen reader labels (AutomationProperties)
- High contrast support
- Focus indicators

---

## Settings & Configuration

### User Settings (AppSettingsService)

| Category | Settings |
|----------|----------|
| **Adapter** | Preferred adapter, Auto-connect, DLL path overrides |
| **Vehicle** | Default profile, Auto-detect enabled, Manual VIN entry |
| **Session** | Auto-save, Timeout defaults, Retry count |
| **Display** | Theme, Language, Units (metric/imperial), Graph style |
| **AI** | Provider (Local/Remote), API endpoint, API key (encrypted) |
| **Export** | Default format, PDF template, Auto-export folder |

### Adapter Configuration (Per Adapter) — Verified Paths

| Adapter | Config Fields | Verified Path |
|---------|---------------|---------------|
| **VAS 6154A (D-PDU)** | DLL path, Resource ID, URID base, Timeout | `C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll` (v34.0.0 x64) |
| **J2534 (MongoosePro)** | DLL path (x86), Device name, Protocol, Filter config | `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll` v1.1.16.0 |
| **Simulator** | Scenario file, Latency injection, Error injection | — |

### VCDS Labels Path

- **Default**: `C:\Ross-Tech\VCDS\Labels\`
- **Override**: `VcdsLabelsPath` in `%LOCALAPPDATA%\AudiAIDiagnostic\settings.json`
- **UI**: Shown on Settings page, no folder picker in UI

---

## Immediate UI Tasks (Prioritized)

| # | Task | View/ViewModel | Dependency | Source-Backed Detail |
|---|------|----------------|------------|----------------------|
| 1 | Adapter selector in HardwareView | `HardwareView.xaml`, `InterfacesViewModel` | `IAdapterProvider` | Show: VAS 6154A (D-PDU v34), MongoosePro JLR (monpj432.dll v1.1.16.0), Simulator |
| 2 | Vehicle profile picker | `VehicleView.xaml`, `VehicleViewModel` | Dynamic profile loader | AutoScan.txt has 338 chassis codes; group by platform (PQ35, MQB, etc.) |
| 3 | Session status bar | `MainViewModel.Workspace` | `OperationContext` | Show adapter, link, protocol, ECU, battery voltage |
| 4 | Auto Scan tree with status | `AutoScanView.xaml`, `AutoScanViewModel` | Diagnostics agent | Use VCDS address `00` for PQ35/MQB = full scan; explicit list for legacy |
| 5 | Live Data PID/MV selector | `LiveDataView.xaml`, `LiveDataViewModel` | Profile measuring blocks | VCDS .lbl parser (`VagLabelLibrary`) loads 1189 files; filter by ECU part number |
| 6 | DTC list with freeze frame | `DiagnosticsView.xaml`, `DiagnosticsViewModel` | Diagnostics agent | Show NRC meaning (from python-udsoncan NRC table) |
| 7 | Report preview/generate | `ReportsView.xaml`, `ReportsViewModel` | `PdfReportGenerator` | Include: VIN, profile, ECU tree, DTCs, live data graphs, readiness |
| 8 | AI panel integration | `AiMechanicView.xaml`, `AiMechanicViewModel` | `IAiMechanic` | Offline RuleBased first; optional OpenAI-compatible for refinement |

---

## VAG Catalog Integration (Already Implemented)

| Feature | Implementation | Source |
|---------|----------------|--------|
| **Label Browser** | `VagCatalogViewModel` + `VagCatalogView` | `AudiAI.App\Views\VagCatalogView.xaml` |
| **Part Number Search** | Exact match → chassis prefix → redirect chain | `VagLabelLibrary` |
| **Chassis Browse** | Filter by chassis (e.g., "8P") | `VagLabelLibrary` |
| **Redirect Resolution** | Exact index letter beats prefix; follows .lbl → .lbl/.clb | `VagLabelRedirect` |
| **Encrypted File Handling** | Shows "krypterad — kan inte läsas" for .clb targets | `VagLabelLibrary` |

---

## References

- [Product Vision](../../product/product-vision.md)
- [Development Roadmap](../../product/development-roadmap.md)
- [UI/UX Design System](../../product/ui-ux-design-system.md)
- [Target Architecture](../../architecture/target-architecture.md)
- [Protocol Architecture](../../architecture/protocol-architecture.md)
- [Diagnostics Handoff](DIAGNOSTICS-HANDOFF.md)
- [VAG Vehicle Database](VAG-VEHICLE-DATABASE.md)
- [Implementation Opportunities](IMPLEMENTATION-OPPORTUNITIES.md)
- [LOCAL-SOFTWARE-INVENTORY.md](LOCAL-SOFTWARE-INVENTORY.md)
- [VCDS-LABEL-DATA.md](../../VCDS-LABEL-DATA.md)
- [REFERENCE-ANALYSIS.md](REFERENCE-ANALYSIS.md) — Comprehensive reference analysis of local diagnostic apps
- [KWP2000 BSE/SIMOS71 Research](../knowledge-base/kwp2000-bse-simos71-research.md) — Physically verified KWP2000/TP2.0 services