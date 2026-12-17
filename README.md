# DiagCore AI

**Unified Windows diagnostic application for Audi, Volkswagen, Seat, Škoda, CUPRA and Volkswagen Commercial Vehicles.**

Read-only vehicle diagnostics with transport-level qualification, Motorsport telemetry visualization, and AI-assisted fault analysis.

> **Status: v0.1.0-dev — Unified development baseline**  
> Integrated checkpoints: Diagnostics `831a7d8` · Application `b1a127e` · Research `1af7a5d`  
> Tag: [`v0.1.0-dev`](https://github.com/musabushi/OBD2tool/releases/tag/v0.1.0-dev)

---

## What works today

| Area | State |
| --- | --- |
| **Transport-level OBD-II qualification** — HW04–HW12 scenario isolation, HW04/HW10 bitmap-only restrictions, session/responder isolation, zero unauthorized native transmission | ✅ Implemented & tested |
| **Motorsport GUI** — RPM/Coolant/Voltage gauges, theme-aware telemetry graphs (dark/light), provenance-styled live data (simulated vs physical) | ✅ Implemented & tested |
| **Universal VAG vehicle selection** — 6 profiles (Audi A3 8P BGU/BSE, etc.), VIN/ECU-based identification | ✅ Implemented |
| **ECU topology** — Logical/physical address distinction, verification states, gateway routing | ✅ Implemented & tested |
| **VAS 6154 TP2.0** — Identification sequence, ISO-TP ComLogicalLink, proper teardown | ✅ Implemented & tested |
| **J2534 x86 host** — Self-contained single-file (95.7 MB), 32-bit verified, simulator + offline tests pass | ✅ Implemented & tested |
| **Offline VAG measuring block decoder** — Reusable, MIT-licensed, 403 lines, 20+ test vectors | ✅ Implemented & tested |
| **Read-only OBD-II** — Mode 01 live data, Mode 03 DTCs, Mode 09 VIN, PID bitmap discovery | ✅ Implemented |
| **Read-only UDS** — 0x22 ReadDataByIdentifier, 0x19 0x02 ReadDTCByStatusMask | ✅ Implemented |
| **AI-assisted fault analysis** — Offline rule engine + optional AI rephrasing (OpenAI-compatible, cloud/local) | ✅ Implemented |
| **PDF reports, history, localization** — QuestPDF, SQLite/EF Core, Swedish/English `.resx` | ✅ Implemented |
| **Automated tests** | ✅ **852 passing** (844 unit + 8 x86 host) |

---

## Safety

- **Strictly read-only** — no ECU flashing, no immobilizer access, no security access bypass, no actuator activation, no undocumented writes
- **Fault codes never cleared automatically**
- **AI layer only analyses data it is handed** — no AI-generated command reaches the vehicle
- **Transport-level authorization at native send boundaries** — `ObdRequestBoundary` enforces qualification before any traffic
- **Automatic polling restrictions during qualification** — no unauthorized reads
- **Stale telemetry rejection** — late results discarded by session-aware buffers
- **Simulation vs physical provenance** — every measurement tagged (`MeasurementProvenance`)

---

## Requirements

- Windows 10 version 2004 (build 19041) or later, or Windows 11
- .NET 10 SDK (pinned to `10.0.404` in `global.json`)
- No ODIS installation required or modified

---

## Quick Start

```powershell
# Clone
git clone https://github.com/musabushi/OBD2tool.git
cd OBD2tool

# Build & test (Release)
dotnet restore
dotnet build AudiAIDiagnostic.sln -c Release
dotnet test AudiAIDiagnostic.sln -c Release

# Launch (auto-builds missing components, resolves J2534 host)
.\Launch-DiagCoreAI.ps1

# Or with simulator mode
.\Launch-DiagCoreAI.ps1 --simulate
```

### Launcher Options

| Flag | Description |
| --- | --- |
| `--simulate` | Enable simulator mode (forwarded to app) |
| `--no-splash` | Disable splash screen (forwarded to app) |
| `--log-level=Debug` | Set log level (also accepts `--log-level Debug`) |
| `--qualify-hw04` … `--qualify-hw12` | Qualification scenario flags (forwarded unchanged) |
| `--qualify-obd2-vas` / `--qualify-obd2-j2534` | Transport qualification (forwarded unchanged) |

The launcher:
- Resolves `AudiAI.App.exe` and `AudiAI.J2534Host.exe` from the repository
- Auto-builds missing components in Release
- Verifies J2534 host is 32-bit (IMAGE_FILE_MACHINE_I386)
- Sets `AUDIAI_J2534_HOST_EXE` environment variable

---

## Desktop Shortcut

A **DiagCore AI** shortcut is created on your Desktop during setup (or run `create_shortcut.ps1` manually).

---

## Architecture

```
AudiAIDiagnostic.sln
src/
  AudiAI.App/              WPF shell, Motorsport MVVM, themes, gauges, graphs
  AudiAI.Core/             Domain models, transport interfaces, abstractions
  AudiAI.Communication/    J2534/VAS discovery, sessions, UDS, qualification
  AudiAI.Vehicle/          VAG profiles, sensor catalogue, measuring block decoder
  AudiAI.AI/               Rule engine + optional AI rephrasing
  AudiAI.Storage/          EF Core, SQLite, migrations
  AudiAI.Reporting/        QuestPDF diagnostic reports
  AudiAI.Bridge32/         x86 bridge probe & protocol server
  AudiAI.J2534Host/        x86 self-contained J2534 host (single-file)
tests/
  AudiAI.Tests/            844 unit tests (qualification, sessions, decoder, UI, VM)
  AudiAI.J2534HostTests/   8 x86 host tests (simulator + offline)
tools/
  LaunchHardwareTest/      14 hardware launch scripts (HW01–HW13)
  CollectEvidence/         Evidence collection for physical tests
  VAS-OBD-II-Test/         VAS D-PDU OBD validation tool
```

### Key Components

| Component | Purpose |
| --- | --- |
| `ObdRequestBoundary` | Transport-level gate: enforces qualification before native send |
| `ObdQualificationPolicy` | HW04–HW12 scenario rules, bitmap-only for HW04/HW10 |
| `DiagnosticSessionManager` | Session lifecycle, responder isolation, one interface per session |
| `Vas6154Tp20Session` | TP2.0 identification, ComLogicalLink, proper teardown |
| `VagMeasuringBlockDecoder` | Offline decoder (MIT), reusable, no vehicle needed |
| `MeasurementProvenance` | Enum: `Simulated` / `Physical` / `Unknown` on every telemetry point |

---

## Interface Discovery

| Transport | Discovery | Connection |
| --- | --- | --- |
| **J2534** | 32-bit & 64-bit registry views, PE header arch check | `BridgeClient` → `AudiAI.J2534Host --j2534` → vendor DLL |
| **VAS 6154** | USB/PnP detection, `PDUAPI_VW.dll` (ISO 22900-2) | D-PDU API over USB; TCP/DoIP fallback |

Rules enforced:
- J2534 and VAS never mixed in one session
- Nothing connects automatically — user clicks **Anslut**
- Failed open shows real exception, never false connection
- Only device open/close and read-only requests

---

## Simulator

`SimulatedPassThru` implements J2534 state machine in memory for bridge tests and `--simulate`:
- Reports `backend: "simulator"` on `ping`
- Answers OBD-II reads and UDS (0x22 VIN, 0x19 0x02 DTCs) for ECUs 0x7E0/0x7E1
- Addresses outside known ECUs stay silent (no invented data)
- No clear-codes, writes, security access, or actuator activation

---

## What remains before on-car claims

| # | Verification |
| --- | --- |
| 1 | `PassThruConnect` against car (ignition on, engine off) — JLR variant unverified |
| 2 | OBD-II reads (VIN, DTCs, supported PIDs, live data) on real A3 8P |
| 3 | UDS addresses 0x7E0/0x7E1/0x7E2 and DID 0xF190 on car |
| 4 | VAS 6154 D-PDU API path (module connect + read-only 0x22/0x19 0x02) |
| 5 | Package published `AudiAI.J2534Host` with deployed app |

No ECU write, clear-DTC, security access, coding, or actuator activation exists in this build.

---

## Engineering Skills (11)

All skills preserved in `.agents/skills/`:
- `automotive-library-integration`
- `automotive-protocol-engineering`
- `automotive-research`
- `diagnostic-quality-assurance`
- `dpdu-api`
- `ecu-topology-discovery`
- `elm327-stn-engineering`
- `j2534-passthru`
- `vag-diagnostics`
- `vehicle-identification`

---

## Knowledge Base

| Area | Path |
| --- | --- |
| ECU addressing & VAG topology | `docs/knowledge-base/ecu-addressing.md` |
| J2534 reference & VW D-PDU | `docs/knowledge-base/j2534-reference.md` |
| KWP2000 / BSE / Simos 7.1 | `docs/knowledge-base/kwp2000-bse-simos71-research.md` |
| Diagnostic safety & hardware validation | `docs/knowledge-base/diagnostic-safety.md` |
| Research index | `docs/research/README.md` |

---

## License

MIT for reusable components (measuring block decoder, etc.). See `THIRD-PARTY-NOTICES.md` for attributions.

Application code: proprietary — see `LICENSE` (if present) or contact author.

---

## Roadmap

See [`docs/product/development-roadmap.md`](docs/product/development-roadmap.md) — updated with **v0.1.0-dev milestone**.

---

## Repository Status

- **Default branch**: `master` (tagged `v0.1.0-dev`)
- **Integration branches preserved locally**: `diagcore-application`, `diagcore-diagnostics`, `diagcore-research`, `integration/master-unified`
- **Working tree**: Clean
- **No secrets**: Gitleaks scan clean on integration range