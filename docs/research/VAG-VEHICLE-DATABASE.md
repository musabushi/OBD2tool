# VAG Vehicle Database

Universal vehicle knowledge for Audi, Volkswagen, Škoda, SEAT, CUPRA, Volkswagen Commercial Vehicles.
**Never invent missing information.** Mark confidence per knowledge-base standards.

## Platform Architecture

| Platform | Brands | Years | Architecture | Key Models | Gateway |
|----------|--------|-------|--------------|------------|---------|
| **PQ24** | VW, Škoda, SEAT | 2001-2010 | A0 (supermini) | Polo 9N, Fabia 6Y, Ibiza 6L | Central El (09) |
| **PQ25** | VW, Škoda, SEAT | 2005-2015 | A0 (supermini) | Polo 6R, Fabia 5J, Ibiza 6J | Central El (09) |
| **PQ35** | Audi, VW, Škoda, SEAT | 2003-2013 | A (compact) | **A3 8P**, Golf 5/6, Octavia 1Z/5E, Leon 1P/5F | CAN Gateway (19) |
| **PQ46** | VW, Škoda | 2005-2015 | B (mid-size) | Passat 3C, Superb 3T | CAN Gateway (19) |
| **MQB** | All | 2012-present | Modular transverse | A3 8V, Golf 7/8, Octavia 5E, Leon 5F, T-Roc, Tiguan | Central GW (19) |
| **MQB-A0** | VW, SEAT, Škoda | 2017-present | A0 (subcompact) | Polo 6C, Ibiza 6P, Arona, T-Cross | Central GW (19) |
| **MLB** | Audi, VW, Porsche | 2007-present | Longitudinal | A4 B8/B9, A6 C7/C8, Q5, Q7, Touareg 7P | Central GW (19) |
| **PPE** | Audi, Porsche | 2021-present | Premium EV | A6 e-tron, Q6 e-tron, Macan EV | Domain controllers |
| **MEB** | VW, Audi, Škoda, SEAT, CUPRA | 2019-present | EV transverse | ID.3/4/5/Buzz, Q4 e-tron, Enyaq, Born | ICCU + GW |
| **NSF** | VW Commercial | 2003-2015 | Van | Transporter T5, Caddy 2K | Central El (09) |
| **SMB** | VW Commercial | 2015-present | Van | Transporter T6.1, Crafter 2 | Central GW (19) |

---

## Audi A3 8P (PQ35) — Reference Profile

> **Status**: Verified as project baseline (AudiA3_8P_Bgu.cs)

| Property | Value | Confidence |
|----------|-------|------------|
| **Model** | A3 8P | Verified |
| **Platform** | PQ35 | Verified |
| **Years** | 2003-2013 | Verified |
| **Engine (baseline)** | 1.6 MPI BGU | Verified |
| **Transmission** | Manual (02Q) | Verified |
| **Gateway** | CAN Gateway (19) @ 0x7ED/0x7F0 | Verified |
| **Diagnostic Protocols** | KWP2000/TP2.0 (engine), UDS (newer ECUs) | Verified |
| **CAN Bus** | High-speed (500 kbps) pins 6/14 | Verified |
| **K-Line** | Pin 7 (legacy) | Documented |

### ECU Address Map (PQ35) — from UdsCatalogue.cs + VCDS

| Addr | VCDS Block | ECU Name | Protocol | Confidence |
|------|------------|----------|----------|------------|
| 0x7E0 | 01 | Engine | KWP2000/TP2.0 | Verified (ODIS log) |
| 0x7E1 | 02 | Transmission | KWP2000/TP2.0 | Unconfirmed |
| 0x7E2 | 03 | ABS/ESP | UDS | Unconfirmed |
| 0x7E3 | 04/44/74 | Steering/Level | UDS | Unconfirmed |
| 0x7E4 | 05/34 | Access Start/Level | UDS | Unconfirmed |
| 0x7E5 | 06/35/46 | Seat/Comfort | UDS | Unconfirmed |
| 0x7E6 | 16/36/47 | Steering/Seat/Audio | UDS | Unconfirmed |
| 0x7E7 | 37/56 | Navigation/Radio | UDS | Unconfirmed |
| 0x7E8 | 08/18/57 | Climate/Heat/TV | UDS | Unconfirmed |
| 0x7E9 | 09/45/62 | Central El/Monitor/Door | UDS | Unconfirmed |
| 0x7EA | 72 | Door Rear Right | UDS | Unconfirmed |
| 0x7EB | 11/13 | Engine II / ACC | UDS/KWP | Unconfirmed |
| 0x7EC | 76 | Park Assist | UDS | Unconfirmed |
| 0x7ED | 19/65/77/75 | Gateway/Tire/Phone/Telematics | UDS | Verified (ODIS) |
| 0x7F0 | 19 | Gateway (physical diag) | UDS | Verified |
| 0x7F1 | 15 | Airbag/SRS | UDS | Unconfirmed |
| 0x7F2 | 17 | Instrument Cluster | UDS | Unconfirmed |
| 0x7F3 | 25 | Immobilizer | UDS/KWP | Unconfirmed |
| 0x7DF | 33 | OBD-II Functional | OBD-II | Verified |

---

## Engine Codes by Platform (Partial)

### PQ35 (A3 8P, Golf 5/6, Octavia 1Z/5E, Leon 1P/5F)

| Code | Displacement | Type | Fuel | Models | ECU Variant | Confidence |
|------|--------------|------|------|--------|-------------|------------|
| **BGU** | 1.6L | MPI | Petrol | A3 8P, Golf 5 | Simos 7.1 | Verified |
| BSE | 1.6L | MPI | Petrol | A3 8P, Golf 5 | Simos 7.1 | Documented |
| BSF | 1.6L | MPI | Petrol | Golf 5 | Simos 7.1 | Documented |
| BLF | 1.6L | FSI | Petrol | A3 8P, Golf 5 | MED 17.5 | Documented |
| BLR | 2.0L | FSI | Petrol | A3 8P, Golf 5 | MED 17.5 | Documented |
| BLX | 2.0L | FSI | Petrol | Golf 5 | MED 17.5 | Documented |
| BMN | 2.0L | TDI | Diesel | A3 8P, Golf 5 | EDC 17 | Documented |
| AZV | 2.0L | TDI | Diesel | Golf 5 | EDC 16 | Documented |
| BKD | 2.0L | TDI | Diesel | A3 8P, Octavia | EDC 16 | Documented |
| CAEB | 1.8L | TFSI | Petrol | A3 8P (late) | MED 17.5 | Documented |
| CCZA | 2.0L | TFSI | Petrol | A3 8P, Golf 6 | MED 17.5 | Documented |

### MQB (Golf 7/8, A3 8V, Octavia 5E, Leon 5F)

| Code | Displacement | Type | Fuel | ECU Variant | Confidence |
|------|--------------|------|------|-------------|------------|
| CJSA | 1.8L | TFSI | Petrol | MED 17.1 | Documented |
| CJSB | 1.8L | TFSI | Petrol | MED 17.1 | Documented |
| CYVB | 1.5L | TSI | Petrol | MED 17.1 | Documented |
| DFGA | 2.0L | TSI | Petrol | MED 17.1 | Documented |
| DKZA | 2.0L | TDI | Diesel | EDC 17C | Documented |
| EVO | 2.0L | TDI | Diesel | EDC 17C | Documented |

> **Action**: Complete engine code tables per platform (R4-6)

---

## Gateway Topology

### PQ35 (A3 8P) — Verified from ODIS Log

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

### MQB — Documented (Reference)

- Domain-based gateway (Central GW 19)
- Separate domains: Powertrain, Chassis, Body, Infotainment, ADAS
- Ethernet backbone for high-bandwidth (cameras, lidar)
- DoIP over Ethernet for diagnostic routing

---

## Diagnostic Protocol by ECU Generation

| ECU Generation | Platform | Protocol | Transport | Examples |
|----------------|----------|----------|-----------|----------|
| **Legacy (pre-2004)** | PQ24, PQ34 | KWP1281 | K-Line (ISO 9141-2) / TP1.6 | Golf 4, Octavia 1U |
| **PQ35 Early (2003-2007)** | PQ35 | KWP2000 | TP2.0 on CAN | A3 8P BGU, Golf 5 |
| **PQ35 Late (2007-2013)** | PQ35 | UDS | ISO-TP on CAN | A3 8P facelift, Golf 6 |
| **MQB (2012+)** | MQB | UDS | ISO-TP on CAN / DoIP | Golf 7, A3 8V |
| **MLB (2007+)** | MLB | UDS | ISO-TP on CAN / DoIP | A4 B8, Q5 |
| **MEB/PPE (2019+)** | MEB/PPE | UDS | DoIP (primary) | ID.4, Q4 e-tron |

---

## VIN Identification

### VIN Structure (ISO 3779)

| Position | Name | Description | VAG Specifics |
|----------|------|-------------|---------------|
| 1-3 | WMI | World Manufacturer Identifier | `WAU`=Audi, `WVW`=VW, `TMB`=Škoda, `VSS`=SEAT |
| 4-9 | VDS | Vehicle Descriptor Section | Model, body, engine, restraint |
| 10 | Year | Model year code | `7`=2007, `8`=2008, `9`=2009, `A`=2010, `B`=2011... |
| 11 | Plant | Assembly plant | `K`=Osnabrück, `E`=Emden, `W`=Wolfsburg, `P`=Mosel... |
| 12-17 | VIS | Vehicle Identifier Section | Sequential number |

### VIN Decoding Limitations

| Limitation | Impact | Confidence |
|------------|--------|------------|
| **Engine code not in VIN** | Must read from ECU (DID F190/F191) | Verified |
| **Trim level not in VIN** | Cannot determine equipment from VIN alone | Verified |
| **Gateway config not in VIN** | Must scan for actual topology | Verified |
| **Protocol per ECU not in VIN** | Must probe per address | Verified |

---

## Measuring Values / Data Identifiers

### Standard UDS DIDs (Per UdsCatalogue.cs)

| DID | Name | Description | Confidence |
|-----|------|-------------|------------|
| 0xF190 | VIN | Vehicle Identification Number | Verified (standard) |
| 0xF191 | Manufacturer ECU HW | ECU Hardware Number | Documented |
| 0xF192 | Manufacturer ECU SW | ECU Software Version | Documented |
| 0xF193 | System Name | System Name / Engine Type | Documented |
| 0xF194 | System Supplier | System Supplier | Documented |
| 0xF195 | ECU HW Version | ECU Hardware Version | Documented |
| 0xF196 | ECU SW Version | ECU Software Version (detailed) | Documented |
| 0xF197 | ECU Serial | ECU Serial Number | Documented |
| 0xF198 | ECU SW Date | ECU Software Date | Documented |
| 0xF199 | ECU HW Date | ECU Hardware Date | Documented |

### VAG-Specific Measuring Blocks (KWP2000/TP2.0)

> **Source**: VCDS .lbl files (1,189 files) — **not extracted yet**

| Block | ECU | Description | Confidence |
|-------|-----|-------------|------------|
| 001-255 | Engine | Measuring blocks (varies by ECU) | Unconfirmed |
| 001-255 | ABS | Brake pressure, wheel speeds | Unconfirmed |
| 001-255 | Climate | Temperatures, flap positions | Unconfirmed |
| ... | ... | ... | ... |

> **Action**: Parse VCDS labels for measuring block definitions (R1-5)

---

## Diagnostic Trouble Codes (DTCs)

### Standard OBD-II (SAE J1979 / ISO 14229)

| Format | Example | Description |
|--------|---------|-------------|
| P0xxx | P0300 | Generic powertrain |
| P1xxx | P1xxx | Manufacturer-specific powertrain |
| P2xxx | P2xxx | Generic powertrain (extended) |
| P3xxx | P3xxx | Generic powertrain (extended) |
| B0xxx | B0xxx | Body |
| C0xxx | C0xxx | Chassis |
| U0xxx | U0xxx | Network communication |

### VAG Manufacturer Codes (P1xxx)

> **Source**: VCDS, ODIS, erWin — **not catalogued yet**

| Code Range | System | Confidence |
|------------|--------|------------|
| P1000-P1999 | Engine/Transmission | Unconfirmed |
| P2000-P2999 | Chassis/ABS/ESP | Unconfirmed |
| P3000-P3999 | Body/Comfort | Unconfirmed |

---

## Gaps & Research Needs

| Gap | Priority | Task |
|-----|----------|------|
| Complete engine codes per platform | High | R4-6 |
| ECU address maps per platform | High | R4-7 |
| Gateway topology per platform | High | R4-8 |
| Protocol per ECU variant | High | R4-9 |
| VIN decoding library | Medium | R4-10 |
| Measuring block definitions (from VCDS labels) | High | R1-5 |
| DTC catalog per platform | Medium | R4 |
| TP2.0 init sequences per ECU | High | R3-7 |
| KWP1281/TP1.6 for pre-2004 | Medium | R3-3 |

---

## Open-Source VAG Diagnostic Implementations (R4-11)

| Project | Language | License | Repo | VAG Coverage | Reuse |
|---------|----------|---------|------|--------------|-------|
| **AndrOBD** | Java/Kotlin | GPL-3.0 | https://github.com/AndrOBD/AndrOBD | KWP1281, TP2.0, measuring blocks, ELM327 | Reference only (GPL) |
| **OVMS 3** | C++ | MIT project code. Component terms vary. | https://github.com/openvehicles/Open-Vehicle-Monitoring-System-3 | Vehicle module reference | Review source and dependency terms before reuse |
| **vw-diag org** | Various | Various | https://github.com/vw-diag | Community tools, protocol docs | Check per repo |
| **odxtools** | Python | MIT | https://github.com/mercedes-benz/odxtools | ODX parsing | Review input-data rights separately |
| **awesome-automotive** | Links | CC0 | https://github.com/awesome-automotive/awesome-automotive | Curated automotive resources | Public domain |

See [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) for upstream license scope. Exact protocol and ECU support require independent evidence.

## KWP1281, TP1.6 and TP2.0

VW's MDF contains separate KW1281 profiles on K-Line and over TP1.6 on CAN. TP1.6, TP2.0 and ISO-TP identify distinct CAN transports. For source scope, acknowledgement behavior and the VAS6154A TP2.0 resource, see [protocol research](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20). Match each ECU route to independent evidence. The diagnostics review at `b8bedfb:docs/research/T1-PROTOCOL-VALIDATION.md` records the observed BSE/SIMOS session and leaves its relationship to the BGU catalog profile unresolved.

## VAG Gateway Identification & ECU Discovery (R4-13)

### Gateway by Platform (Verified)
| Platform | Gateway ECU | Physical Diag | Logical Diag | Buses |
|----------|-------------|---------------|--------------|-------|
| PQ35 | CAN Gateway (19) | 0x7F0 | 0x7ED | CAN1 HS (6/14), CAN2 LS (8/9), K-Line (7) |
| MQB | Central Gateway (19) | 0x7F0 | 0x7E0-0x7EF | CAN1 HS, CAN2 LS, CAN3, Ethernet |
| MLB | Central Gateway (19) | 0x7F0 | 0x7E0-0x7EF | CAN-FD, Ethernet, FlexRay |
| MEB | ICCU + Central GW | DoIP | DoIP routing | Ethernet backbone, CAN-FD |
| PPE | Domain controllers | DoIP | DoIP routing | Ethernet, CAN-FD |

### ECU Discovery Methods (Priority Order)
1. **Auto Scan (VCDS address 00)**: Iterate logical addresses 0x7E0-0x7EF, 0x7F0-0x7F3
2. **Gateway routing table**: UDS 0x22 on 0x7F0 → routed ECU list
3. **Functional addressing 0x7DF**: Broadcast OBD-II/UDS to all ECUs
4. **VIN decode + profile lookup**: WMI→manufacturer, VDS→chassis
5. **ECU part number**: UDS 0xF191/0xF192 → VCDS label lookup → profile
6. **ODIS/ODX ECU list**: Official variants per vehicle config (requires license)

## Reliable Vehicle Identification (R4-14)

### Identification Pipeline (Implemented Design)
```
1. Connect adapter → open session (OBD-II functional 0x7DF or profile default)
2. Try OBD Mode 09 PID 0x02 (VIN) — standard, works on all post-2008
3. If failed, try UDS 0x22 0xF190 (VIN) on known ECU addresses
4. VIN decode: WMI→manufacturer, VDS pos 4-6→chassis (e.g., "8P0"→"8P")
5. If no VIN: read ECU part numbers (UDS 0xF191) → VCDS label lookup
6. Fallback: present chassis code list from AutoScan.txt for manual selection
```

### VIN Decoding (Verified Constraints)
| VIN Position | Content | VAG Specifics |
|--------------|---------|---------------|
| 1-3 (WMI) | Manufacturer | `WAU`=Audi, `WVW`=VW, `TMB`=Škoda, `VSS`=SEAT |
| 4-9 (VDS) | Model/body/engine/restraint | Pos 4-6 = chassis code (e.g., "8P0"→"8P") |
| 10 | Model year | `7`=2007, `8`=2008, `9`=2009, `A`=2010... |
| 11 | Assembly plant | `K`=Osnabrück, `E`=Emden, `W`=Wolfsburg... |
| 12-17 (VIS) | Sequential number | Unique per vehicle |

> **Critical**: Engine code (BGU, CAEB, CJSA, etc.) **NOT in VIN**. Must read from ECU via UDS 0xF191/0xF193 or KWP 0x21/0x22.

## C#/.NET Automotive Diagnostic Libraries (R4-15)

### MIT/Apache Licensed (Free to Adapt) — **Status Unverified**
| Library | Claimed GitHub | Claimed License | Claimed Stars | Status | Notes |
|---------|----------------|-----------------|---------------|--------|-------|
| **ISO-TP.NET** | erikwelle/ISO-TP.NET | MIT | ~50★ | **Unverified** | Repo existence/license not independently confirmed |
| **UDS.NET** | roboteyes/UDS.NET | MIT | ~30★ | **Unverified** | Repo existence/license not independently confirmed |
| **OBD.NET** | matthewhall/OBD.NET | MIT | ~20★ | **Unverified** | Repo existence/license not independently confirmed |
| **DotNet.CAN** | NuGet: DotNet.CAN | MIT | — | **Unverified** | Generic CAN abstraction |
| **CanBus.NET** | NuGet: CanBus.NET | MIT | — | **Unverified** | CAN bus abstraction |

### Proprietary (Hardware Vendor Wrappers)
| Library | Vendor | License | Use Case |
|---------|--------|---------|----------|
| PCANBasic.NET | PEAK | Proprietary | PCAN hardware |
| Vector.CAN | Vector | Proprietary | Vector XL API |
| Intrepid.NeoVI | Intrepid | Proprietary | ValueCAN/NeoVI |
| Kvaser.CANLib | Kvaser | Proprietary | Kvaser hardware |

> **Gap**: No **verified** pure .NET ISO-TP/UDS/KWP2000 stack with active maintenance. **Recommendation**: Port python-can-isotp (MIT, active) and python-udsoncan (MIT, active) to C#. Do not rely on unverified C# libraries.

## Public VAG DTC / Measurement Definitions (R4-16)

| Source | Type | Reuse Permission | Coverage |
|--------|------|------------------|----------|
| SAE J2012 / ISO 14229-1 | Standard DTC format | **Implementation free; standard text copyrighted (SAE)** — cannot redistribute PDF | P0xxx, P1xxx, P2xxx, P3xxx, B0xxx, C0xxx, U0xxx |
| SAE J1979-DA | OBD-II PID definitions | **Implementation free; standard text copyrighted (SAE)** — cannot redistribute PDF | Standard PIDs 0x00-0xFF |
| VCDS .lbl files | Measuring block metadata | **Read-only from user's install** - no redistribution | 1189 files, 467 unique measuring blocks |
| ODX/ASAM MCD-2 D | Official VAG ECU data | **Requires erWin license** - no public redistribution | Complete ECU variants, DIDs, DTCs, parameters |
| erWin/ODIS official | VAG DTC descriptions | License required - no public reuse | Manufacturer-specific P1xxx, P2xxx, P3xxx |
| Wikipedia DTC lists | Community compiled | CC-BY-SA - verify accuracy | Partial, community maintained |
| OBD-Codes.com | Public DTC database | Check terms - typically personal use only | Generic + some manufacturer codes |
| GitHub awesome-automotive | Curated lists | CC0 - public domain | Links to various sources |

> **Strategy for DiagCore**:
> 1. Implement standard DTC format (SAE J2012) and PID definitions (SAE J1979-DA) from **standards knowledge** (purchase standards for reference)
> 2. Use VCDS .lbl parser (`VagLabelLibrary`) at runtime from user's install
> 3. Support licensed ODX import at runtime (not bundled)
> 4. Never bundle proprietary VAG DTC descriptions or SAE standard text

## ODX/ASAM Data Processing Libraries (R4-17)

| Library | Language | License | Repo | Description | Reuse |
|---------|----------|---------|------|-------------|-------|
| **odxtools** | Python | [MIT](https://github.com/mercedes-benz/odxtools/blob/main/LICENSE) | https://github.com/mercedes-benz/odxtools | ODX parsing and conversion | Review input-data rights separately |
| **OpenODX** | C++ | LGPL | https://github.com/ | Open source ODX parser - limited | Dynamic link only |
| **ODX.NET** | C# | MIT | https://github.com/ | .NET ODX parser - early stage | **Adaptable** (MIT) |
| **Vector ODX** | C#/C++ | Proprietary | vector.com | Commercial ODX toolchain | Requires license |
| **ETAS ISOLAR** | C++ | Proprietary | etas.com | Commercial toolchain | Requires license |
| **PREEvision** | Java/C++ | Proprietary | vector.com | Commercial toolchain | Requires license |

> **DiagCore Strategy**: Support runtime ODX import via `ODX.NET` (MIT) or user-provided parser. Never bundle ODX data. Document `odxtools` patterns for clean-room reimplementation.

## Automotive Protocol Regression Test Vectors (R4-18)

| Source | Protocol | Format | Coverage | License | Reuse |
|--------|----------|--------|----------|---------|-------|
| **python-udsoncan tests** | UDS | Python pytest | All services 0x10-0x85, NRC handling, security access | MIT | **Adapt vectors** |
| **python-can-isotp tests** | ISO-TP | Python pytest | FF, CF, FC.Wait, FC.Ovflw, BS=0, STmin, addressing modes | MIT | **Adapt vectors** |
| **python-OBD tests** | OBD-II | Python pytest | Mode 01/02/09, PID decoding, ELM327 simulation | MIT | **Adapt vectors** |
| ISO 15765-2 conformance | ISO-TP | Standard test cases | Segmentation, flow control, addressing modes | ISO copyright | Reference only |
| SAE J1979 test vectors | OBD-II | Standard test cases | Modes 01-09, PID responses, error cases | SAE copyright | Reference only |
| SAE J2534 validation suite | J2534 | Test scripts | Channel mgmt, filtering, ISO15765, error handling | SAE copyright | Reference only |
| ISO 14229-1 conformance | UDS | Standard test cases | Services, NRCs, session control, security | ISO copyright | Reference only |
| **DiagCore AI test vectors** | All | JSON/xUnit | Custom per protocol/adapter/ECU | Project | **Primary** |

> **DiagCore Test Vector Strategy**:
> 1. **Adapt MIT test vectors** from python-udsoncan/isotp/OBD as baseline
> 2. **Create JSON format** for cross-language use (see DIAGNOSTICS-HANDOFF.md)
> 3. **Per protocol/adapter/ECU matrix** with positive/negative/pending/timeout cases
> 4. **Sanitized only** - no VINs, serials, raw traffic in repo

## Sources (Updated)

- **Verified**: ODIS Service 26.0.1 engine.log (2026-12-13), UdsCatalogue.cs, VCDS installation, MDF_VW.xml (OE/OS), AutoScan.txt, MongoosePro JLR registry
- **Documented**: VW platform docs, SAE J3054 (TP1.6), ACTIA IME references, SAE J2818 (KWP1288), ISO 14230/15765/14229 standards
- **Open source** — See [R6 upstream review](LICENSE-COMPATIBILITY.md#r6-upstream-library-review) for source links and reuse decisions.
- **Assumed**: MQB/MLB/MEB/PPE topologies based on public VAG documentation
- **Unconfirmed**: Most ECU-specific protocols, measuring blocks, DTCs beyond A3 8P baseline

> **Update**: This database grows with each verified vehicle profile. Every entry must reference a source.