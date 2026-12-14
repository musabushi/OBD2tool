# DiagCore AI — Automotive Diagnostic Research

Use the [T1 protocol validation](T1-PROTOCOL-VALIDATION.md) for checked implementation inputs. It supersedes conflicting vehicle, transport, cancellation and library claims in the historical research reports, including the unmerged R4/R5 material at `1e91190`.

Systematic research for the Audi AI Diagnostic System (DiagCore AI). This directory contains structured findings from the research phases defined in the automotive-research skill.

## Research Phases

| Phase | Status | Description |
|-------|--------|-------------|
| **R0** | ✅ Complete | Initialization — Read project docs, identify gaps, create skill |
| **R1** | 🔄 In Progress | Local diagnostic software investigation (VCDS, ODIS, D-PDU, VAS, J2534) |
| **R2** | ⏳ Planned | Open-source library research |
| **R3** | ⏳ Planned | Automotive protocol knowledge base |
| **R4** | ⏳ Planned | Universal VAG vehicle database |
| **R5** | ⏳ Planned | Development acceleration & implementation opportunities |

## Documentation Index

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

## Confidence Levels

Per [knowledge-base/README.md](../knowledge-base/README.md):

- **Verified** — Directly observed in code, configuration, execution, or log. State level, version, environment.
- **Documented** — Described in a named standard, vendor source, or project documentation. Cite source and version.
- **Assumed** — Hypothesis that can be investigated. State what evidence would decide it.
- **Unconfirmed** — Insufficient evidence for the claim.

## Current Baseline (from `51e8aaa`)

- **Project**: Audi AI Diagnostic System (.NET 10 / WPF / CommunityToolkit.Mvvm)
- **Target vehicle**: Audi A3 8P / BGU (PQ35 platform)
- **Adapters**: VAS 6154A (USB, RNDIS, DoIP), MongoosePro JLR (J2534)
- **APIs**: VW D-PDU API 34.0.0 (OE/OS/VCTool), J2534 (x86 host)
- **Implemented**: OBD-II Modes 01/02/03/07/09, UDS 0x22/0x19, Auto Scan (simulated), TP2.0 probe
- **Verified**: D-PDU CLL with URID table, J2534 11-bit ISO-TP framing with test doubles
- **Unconfirmed**: Physical ECU responses, KWP2000/TP2.0 on vehicle, DoIP end-to-end

## Quick Links

- [AGENTS.md](../../AGENTS.md) — Project working rules
- [Product Vision](../../docs/product/product-vision.md)
- [Development Roadmap](../../docs/product/development-roadmap.md)
- [Target Architecture](../../docs/architecture/target-architecture.md)
- [Protocol Architecture](../../docs/architecture/protocol-architecture.md)
- [Knowledge Base Index](../knowledge-base/README.md)
