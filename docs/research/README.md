# DiagCore AI — Automotive Diagnostic Research

Systematic research for the Audi AI Diagnostic System (DiagCore AI). This directory contains structured findings from the research phases defined in the automotive-research skill.

## Research Phases

| Phase | Status | Description |
|-------|--------|-------------|
| **R0** | ✅ Complete | Initialization — Read project docs, identify gaps, create skill |
| **R1** | ✅ Complete | Local diagnostic software investigation (VCDS, ODIS, D-PDU, VAS, J2534) |
| **R2** | ✅ Complete | Open-source library research |
| **R3** | ✅ Complete | Automotive protocol knowledge base |
| **R4** | ✅ Complete | Universal VAG vehicle database |
| **R5** | ✅ Complete | Implementation readiness assessment |

## Documentation Index

### Active Reference Documents (for agent guidance)

| File | Purpose |
|------|---------|
| [RESEARCH-BACKLOG.md](RESEARCH-BACKLOG.md) | Prioritized research tasks and findings |
| [SOURCE-REGISTRY.md](SOURCE-REGISTRY.md) | Catalog of all research sources with versions and access methods |
| [LOCAL-SOFTWARE-INVENTORY.md](LOCAL-SOFTWARE-INVENTORY.md) | Inventory of locally installed diagnostic software |
| [OPEN-SOURCE-LIBRARIES.md](OPEN-SOURCE-LIBRARIES.md) | Evaluated open-source automotive libraries |
| [LICENSE-COMPATIBILITY.md](LICENSE-COMPATIBILITY.md) | License analysis for reusable components |
| [VAG-VEHICLE-DATABASE.md](VAG-VEHICLE-DATABASE.md) | Vehicle platforms, ECUs, engine codes, protocols |
| [PROTOCOL-RESEARCH.md](PROTOCOL-RESEARCH.md) | Protocol specifications and implementation notes |
| [IMPLEMENTATION-OPPORTUNITIES.md](IMPLEMENTATION-OPPORTUNITIES.md) | Reusable code, gaps, architectural improvements |
| [DIAGNOSTICS-HANDOFF.md](DIAGNOSTICS-HANDOFF.md) | Findings for diagnostics/communication agents |
| [APPLICATION-HANDOFF.md](APPLICATION-HANDOFF.md) | Findings for UI/application agents |
| [REFERENCE-ANALYSIS.md](REFERENCE-ANALYSIS.md) | Comprehensive reference application analysis |
| [kwp2000-bse-simos71-research.md](../knowledge-base/kwp2000-bse-simos71-research.md) | Physically verified KWP2000/TP2.0 services for BSE/SIMOS71 |

### Historical Reports (for reference only — not active agent guidance)

| File | Status | Superseded By |
|------|--------|---------------|
| [R3-IMPLEMENTATION-HANDOFF.md](R3-IMPLEMENTATION-HANDOFF.md) | Historical | DIAGNOSTICS-HANDOFF.md, IMPLEMENTATION-OPPORTUNITIES.md |
| [R3-QUALITY-REPORT.md](R3-QUALITY-REPORT.md) | Historical | DIAGNOSTICS-HANDOFF.md, kwp2000-bse-simos71-research.md |
| [R4-CORRECTION-REPORT.md](R4-CORRECTION-REPORT.md) | Historical | PROTOCOL-RESEARCH.md, ecu-addressing.md |
| [R5-IMPLEMENTATION-READINESS.md](R5-IMPLEMENTATION-READINESS.md) | Historical | IMPLEMENTATION-OPPORTUNITIES.md |
| [R6-QUALITY-REPORT.md](R6-QUALITY-REPORT.md) | Historical | ELM327-IMPLEMENTATION-PLAN.md, STN-REFERENCE.md |
| [T1-PROTOCOL-VALIDATION.md](T1-PROTOCOL-VALIDATION.md) | Historical | PROTOCOL-RESEARCH.md, kwp2000-bse-simos71-research.md |

## Confidence Levels

Per [knowledge-base/README.md](../knowledge-base/README.md):

- **Verified** — Directly observed in code, configuration, execution, or log. State level, version, environment.
- **Documented** — Described in a named standard, vendor source, or project documentation. Cite source and version.
- **Assumed** — Hypothesis that can be investigated. State what evidence would decide it.
- **Unconfirmed** — Insufficient evidence for the claim.

## Current Baseline (from `01b10a4`)

- **Project**: Audi AI Diagnostic System (.NET 10 / WPF / CommunityToolkit.Mvvm)
- **Target vehicle**: Audi A3 8P (BSE/SIMOS71 physically verified; BGU catalog profile)
- **Adapters**: VAS 6154A (USB, RNDIS, DoIP), MongoosePro JLR (J2534)
- **APIs**: VW D-PDU API 34.0.0 (OE/OS/VCTool), J2534 (x86 host)
- **Implemented**: OBD-II Modes 01/02/03/07/09, UDS 0x22/0x19, Auto Scan (simulated), TP2.0 transport + KWP2000 `1A 9B` (physically verified on BSE/SIMOS71), OBD-II qualification mode (`--qualify-obd2-vas` / `--qualify-obd2-j2534`)
- **Verified**: D-PDU CLL with URID table, J2534 11-bit ISO-TP framing with test doubles, TP2.0 STARTCOMM + KWP2000 `1A 9B` → `5A 9B` (BSE/SIMOS71), controlled OBD-II request boundary with bitmap discovery
- **Unconfirmed**: KWP2000 DTC/MWB/VIN on BSE/SIMOS71, DoIP end-to-end, MQB/MEB platforms

## R6 research and protocol references

- [ELM327 commands](ELM327-REFERENCE.md) and [STN commands](STN-REFERENCE.md)
- [Adapter compatibility](ADAPTER-COMPATIBILITY-MATRIX.md) and [Windows identification procedure](BLUETOOTH-OBD-ADAPTERS.md)
- [Implementation plan](ELM327-IMPLEMENTATION-PLAN.md) and [quality report](R6-QUALITY-REPORT.md)
- [VW TP1.6, TP2.0 and KWP1281](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) and diagnostics validation at `b8bedfb:docs/research/T1-PROTOCOL-VALIDATION.md`

## Quick Links

- [AGENTS.md](../../AGENTS.md) — Project working rules
- [Product Vision](../../docs/product/product-vision.md)
- [Development Roadmap](../../docs/product/development-roadmap.md)
- [Target Architecture](../../docs/architecture/target-architecture.md)
- [Protocol Architecture](../../docs/architecture/protocol-architecture.md)
- [Knowledge Base Index](../knowledge-base/README.md)