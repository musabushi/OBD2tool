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

## Sources

- **Verified**: ODIS Service 26.0.1 engine.log (2026-12-13), UdsCatalogue.cs, VCDS installation
- **Documented**: VW platform documentation, SAE J3054 (TP1.6), ACTIA IME references
- **Assumed**: MQB/MLB/MEB topologies based on public documentation
- **Unconfirmed**: Most ECU-specific protocols, measuring blocks, DTCs beyond baseline

> **Update**: This database grows with each verified vehicle profile. Every entry must reference a source.