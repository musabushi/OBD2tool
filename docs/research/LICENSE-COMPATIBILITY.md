# License Compatibility Analysis

DiagCore AI is a **commercial/proprietary** Windows diagnostic application. This document analyzes license compatibility for incorporating or adapting open-source code.

## Project License Context

| Aspect | Status |
|--------|--------|
| **DiagCore AI License** | Proprietary (see LICENSE in repo root) |
| **Distribution** | Commercial Windows application |
| **Source Availability** | Closed source |
| **Linking Model** | Static linking (single .exe + DLLs) |

## License Compatibility Matrix

| License | Can Use in Proprietary App? | Conditions | Verdict |
|---------|----------------------------|------------|---------|
| **MIT** | ✅ Yes | Preserve copyright/license notice | **Preferred** |
| **Apache-2.0** | ✅ Yes | Preserve notices, state changes, patent grant | **Preferred** |
| **BSD-2/3-Clause** | ✅ Yes | Preserve copyright/license notice | **Preferred** |
| **ISC** | ✅ Yes | Preserve copyright/license notice | **Preferred** |
| **LGPL-2.1/3.0** | ✅ Yes (with conditions) | Dynamic linking required; must provide object files or mechanism to relink with modified LGPL library; user must be able to swap library. Static linking triggers GPL-like requirements. | **Use with caution — dynamic link only** |
| **MPL-2.0** | ✅ Yes (with conditions) | File-level copyleft: modifications to MPL-licensed files must be shared. Can statically link if MPL files remain separate. | **Use with caution** |
| **GPL-2.0/3.0** | ❌ No | Viral copyleft — entire combined work becomes GPL | **Cannot use** |
| **AGPL-3.0** | ❌ No | Stronger viral copyleft (network use) | **Cannot use** |
| **Proprietary/Commercial** | ✅ Yes (with license) | Per vendor terms | **Per vendor** |

> **LGPL Clarification**: LGPL libraries *can* be used in proprietary applications if dynamically linked and the user can replace the LGPL component. The application's proprietary code does not become LGPL. However, for a .NET application where dynamic loading of native DLLs is complex, prefer MIT/Apache-2.0/BSD to avoid compliance complexity.

## Current Project Dependencies (from `Directory.Build.props` / `global.json`)

| Package | License | Compatibility |
|---------|---------|---------------|
| `CommunityToolkit.Mvvm` | MIT | ✅ |
| `Microsoft.Extensions.*` | MIT/Apache-2.0 | ✅ |
| `System.Text.Json` | MIT | ✅ |
| `Microsoft.EntityFrameworkCore.Sqlite` | MIT | ✅ |
| `xUnit` | Apache-2.0 | ✅ (test only) |
| `Moq` | BSD-3-Clause | ✅ (test only) |
| `FluentAssertions` | Apache-2.0 | ✅ (test only) |

> **All current dependencies are compatible.**

---

## Evaluated Open-Source Libraries

### ✅ Safe to Reference/Adapt (MIT/Apache-2.0/BSD)

| Library | License | What to Extract |
|---------|---------|-----------------|
| odxtools | MIT upstream | Offline Python ODX parser. Qualify dependencies and input-data rights separately. |
| python-udsoncan | MIT | UDS service classes, NRC codes, ISO-TP integration patterns |
| python-can-isotp | MIT | ISO-TP state machine, flow control, addressing modes |
| Scapy (automotive layers) | GPL-2.0 | **Reference only** — protocol structure, test vectors |
| Wireshark dissectors | GPL-2.0 | **Reference only** — packet format verification |

### ❌ Cannot Incorporate (GPL)

| Library | License | Use Case |
|---------|---------|----------|
| python-OBD | GPL-2.0-only | ELM327 Python library. Use standards and independent vectors for DiagCore PID definitions. |
| AndrOBD | GPL-3.0 | VAG KWP1281/TP2.0 — **reference logic only** |
| OVMS | GPL-3.0 | VAG vehicle modules — **reference logic only** |
| python-can | LGPL-3.0 | CAN interfaces — **avoid, use Microsoft.Extensions or native** |

### ⚠️ Conditional (LGPL/MPL)

| Library | License | Assessment |
|---------|---------|------------|
| No current candidates | — | If found, must dynamic-link and provide relinking capability |

---

## Adaptation vs. Copying Guidelines

### ✅ Permitted (Clean Room / Reference)
- Reading GPL code to **understand algorithms/protocols**
- Writing **own implementation** from protocol specs
- Using **protocol specifications** (ISO, SAE) as primary source
- Adapting **data tables** (PID/DID definitions) from MIT sources
- Copying **MIT/Apache/BSD code** with preserved notices

### ❌ Not Permitted
- Copying GPL code into proprietary codebase
- Statically linking LGPL without relinking mechanism
- Translating GPL code line-by-line to C# (derivative work)
- Including GPL test vectors directly in proprietary test suite

### 📝 Documentation Requirements for MIT/Apache/BSD Adaptations

For each adapted file:
```csharp
// Original: python-udsoncan/services/ReadDataByIdentifier.py
// License: MIT (c) Pierre Rouleau
// Adapted for DiagCore AI: [Date], [Author]
// Changes: Ported to C#, integrated with AudiAI.Core.Models
```

Maintain `THIRD-PARTY-NOTICES.md` in project root.

---

## VAG-Specific Considerations

### VCDS Label Files (.lbl/.clb)
- **Copyright**: Ross-Tech / Robert "Bob" S. (VCDS author)
- **Status**: Encrypted/proprietary format
- **Use**: Cannot copy. Can reverse-engineer format for **interoperability** (EU Software Directive Art. 6 / US DMCA 1201(f))
- **DiagCore Approach**: Build own label database from public sources, user-contributed, official erWin

### ODX/ASAM Data
- **Source**: Official VW/Audi ODX files (require erWin license)
- **License**: Proprietary, confidential
- **Use**: Cannot redistribute. Can use with valid license in-house.
- **DiagCore Approach**: Support licensed ODX import at runtime, not bundled.

### D-PDU API / MDF Files
- **Source**: Volkswagen / Softing
- **License**: Proprietary, NDA-protected
- **Use**: Requires VCI partnership. Local installs for development reference only.
- **DiagCore Approach**: Document interface contracts, test with authorized hardware only.

---

## Decision Log

| Date | Decision | Rationale |
|------|----------|-----------|
| 2026-12-13 | Use python-udsoncan as UDS reference | MIT, comprehensive, well-tested |
| 2026-12-13 | Use python-can-isotp as ISO-TP reference | MIT, clean state machine |
| 2026-12-14 | Use standard definitions for OBD PID work | python-OBD 0.7.3 declares GPL-2.0-only. [Revision and source review](T1-PROTOCOL-VALIDATION.md#upstream-suitability) |
| 2026-12-13 | Reference AndrOBD/OVMS for VAG quirks only | GPL — clean room reimplementation |
| 2026-12-13 | No GPL code in DiagCore source tree | Proprietary product requirement |

---

## Action Items

1. [ ] Create `THIRD-PARTY-NOTICES.md` in repo root
2. [ ] Add license headers to any adapted MIT/Apache code
3. [ ] Document clean-room reimplementation of VAG-specific protocols
4. [ ] Verify all NuGet packages remain MIT/Apache/BSD compatible
5. [ ] Legal review before any LGPL dependency adoption