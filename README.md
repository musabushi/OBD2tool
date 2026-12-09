# AUDI AI DIAGNOSTIC

A Windows workshop application for read-only vehicle diagnostics with an AI-assisted fault
analysis layer. The first supported vehicle is an **Audi A3 8P, model year 2007, 1.6 MPI (BGU),
manual transmission**.

> **Status: Phase 1 complete; Phase 3 (communication) and read-only OBD-II reading working.**
> The application starts, discovers installed diagnostic interfaces, stores its data and can open a
> diagnostic session on exactly one discovered interface at a time: J2534 through the 32-bit host,
> VAS 6154 through a TCP/IP DoIP connection. Over an open J2534 session it can read Mode 01 PIDs,
> confirmed DTCs and the VIN, and show live values in an OBD-II measurement table. Nothing is ever
> written to the vehicle.

## What works today

| Area | State |
| --- | --- |
| WPF shell, dark workshop theme, sidebar navigation | Working |
| Audi A3 8P / 1.6 MPI BGU vehicle profile with 20 sensor definitions | Working |
| J2534 discovery across the 64-bit **and** 32-bit registry views | Working |
| J2534 driver architecture check from the PE header (no DLL is loaded) | Working |
| VAS 6154 detection through USB / Plug and Play | Working |
| 32-bit bridge probe: loads a J2534 driver, checks exports, calls `PassThruOpen`/`Close` | Working — the attached adapter answers `STATUS_NOERROR` (no channel, no vehicle traffic) |
| 32-bit bridge protocol: `ping`/`open`/`connect`/`close`/`obdRequest` over JSON lines, with timeout and error mapping | Working against the simulator and the J2534 host |
| Dual-interface diagnostic sessions, one interface per session (never mixed) | Implemented; J2534 device open verified, VAS TCP/DoIP not yet reachable on the test bench |
| Per-interface **Anslut** / **Koppla från** in the interface table, with honest success/error text | Working |
| Read-only OBD-II: Mode 01 live data, Mode 03 DTCs, Mode 09 VIN | Implemented; awaiting verification on the car |
| **OBD-II** page: per-sensor buttons, supported-PID scan, measurement table, save to JSON | Working |
| SQLite database created by EF Core migration | Working |
| File logging (`%LOCALAPPDATA%\AudiAIDiagnostic\logs`) | Working |
| Automated tests | 155 passing |
| VAG-specific diagnostics | VCDS label-läsare i `AudiAI.Vehicle`; sidan **VAG-katalog** i appen (artikelnummer + chassibläddring, skrivskyddat, ingen hårdvara) |
| AI analysis | **Not implemented** (Phase 7) |
| PDF reports, history | **Not implemented** (Phase 8) |

## Safety

This build is strictly read-only. There is no ECU flashing, no immobilizer access, no security
access bypass, no actuator activation and no undocumented write. Fault codes are never cleared
automatically. No AI-generated command can reach a vehicle: the AI layer can only analyse data it
is handed.

## Requirements

- Windows 10 version 2004 (build 19041) or later, or Windows 11
- .NET 10 SDK (this repository is pinned to `10.0.404` in `global.json`)
- No ODIS installation is required or modified

## Build, run and test

```powershell
dotnet restore
dotnet build AudiAIDiagnostic.sln -c Release
dotnet test AudiAIDiagnostic.sln -c Release
dotnet run --project src\AudiAI.App
```

The J2534 session needs the separate 32-bit host. Publish it once (x86 .NET runtime is not
installed system-wide, so the host is self-contained):

```powershell
dotnet publish src\AudiAI.J2534Host -c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts\j2534host
```

During development `J2534HostLocator` finds `artifacts\j2534host` from the repository root; a
published app looks for the same folder next to `AudiAI.App.exe`.

The application writes to `%LOCALAPPDATA%\AudiAIDiagnostic`:

- `audi-ai-diagnostic.db` - SQLite database
- `logs\audi-ai-YYYYMMDD.log` - rolling log
- `settings.json` - created only when settings are saved

## Interface discovery on the development machine

Discovery is read-only and reports what it actually found. On this machine the 64-bit
`HKLM\SOFTWARE\PassThruSupport.04.04` key does not exist; all providers live in the 32-bit view:

| Provider | Driver | Architecture | Reported state |
| --- | --- | --- | --- |
| Drew Technologies - MongoosePro JLR | `monpj432.dll` 1.1.16.0 | x86 | Incompatible with this 64-bit process |
| SPX Corporation - SPX-MVCI | `C:\SPX\spxvci32.dll` | x86 | Incompatible with this 64-bit process |
| DENSO - TIS Techstream VIM | `ComTol32.dll` 13.0.12.0 | x86 | Incompatible with this 64-bit process |
| VAS 6154 | usbrndis6 (ACTIA I+ME) | USB/RNDIS | Connected: `USB\VID_103A&PID_6154\111111`, `192.168.13.240`, enhet på `192.168.13.69`. Inte en J2534-enhet — DoIP-sessionen är implementerad men port 13400 svarade inte vid kontroll. |

"0 of 4 ready" is therefore the honest result: every installed J2534 driver is 32-bit and cannot
be loaded into the 64-bit UI process. `AudiAI.Bridge32` is the x86 host for them.

The bridge was published self-contained for `win-x86` and used to probe all three drivers
(`--probe <dll>`). Each one loaded, exposed the complete documented J2534 export set, and answered
`PassThruOpen` with `8 ERR_DEVICE_NOT_CONNECTED` — no adapter was physically attached at test
time. This proves the 32-bit path works; it does **not** prove any vehicle communication.
Details and the exact vendor messages are in `DEVELOPMENT.md`.

When the MongoosePro JLR adapter was attached, Windows detected it but reported code 39
(`CM_PROB_DRIVER_FAILED_LOAD`). The cause is not a missing or outdated driver: the current official
download from Drew Technologies/OPUS IVS ships a byte-identical 2012 `dtmonpro.sys`, and the block
is the **Windows Driver Policy** added by the 2026 security updates, which no longer trusts drivers
signed only through the old cross-signing program (`sha1RSA`, 2013). Code Integrity event 3077
names the driver and policy `{8F9CB695-5D48-48D6-A329-7202B44607E3}`. Memory integrity is not the
blocker. Details, evidence and the two available remedies are in "Adapter hardware status" in
`DEVELOPMENT.md`; `tools\WindowsDriverPolicy.ps1` reproduces the diagnosis.

The documented `CiTool --remove-policy` call is refused with `0x80070005` on this build, so the
enforcement policy was removed manually on 2026-12-07 (with backups). After the restart the adapter
answers `PassThruOpen` with `STATUS_NOERROR`; whether it can talk to an A3 8P is still unverified.
See "Manual policy removal" in `DEVELOPMENT.md`.

Note that the installed Drew Technologies adapter is **MongoosePro JLR**, not the VAG variant.
Whether it can communicate with an A3 8P is unverified and must not be claimed before it is
tested on the car.

## Repository layout

```
AudiAIDiagnostic.sln
src/
  AudiAI.App/            WPF shell, MVVM view models, views, theme, settings
  AudiAI.Core/           domain models and all transport interfaces (no dependencies)
  AudiAI.Communication/  read-only J2534/VAS discovery, bridge protocol/client and sessions
  AudiAI.Vehicle/        vehicle profiles, sensor catalogue, profile validation
  AudiAI.AI/             AI provider settings and the not-configured placeholder
  AudiAI.Storage/        EF Core DbContext, entities, migrations
  AudiAI.Reporting/      report contract placeholder
  AudiAI.Bridge32/       x86 helper host: driver probe and bridge protocol server
  AudiAI.J2534Host/      x86 host for the native J2534 backend used by diagnostic sessions
tests/
  AudiAI.Tests/          xUnit tests for discovery, profiles, storage, view models and sessions
  AudiAI.J2534HostTests/ opt-in process test for the published 32-bit host
tools/
  WindowsDriverPolicy.ps1  diagnoses (and optionally disables) the 2026 driver-signing policy
  AudiAI.VwDpduProbe/      read-only D-PDU probe for VW PDUAPI_VW.dll (PDUConstruct/PDUGetModuleIds,
                           no vehicle traffic; net10.0 console, no project references)
```

## What is simulated

Nothing is simulated as if it were real. The only non-live components are clearly labelled
placeholders:

- `UnavailableAiMechanicService` returns "not activated in this phase".
- `UnavailableReportGenerator` returns a failure instead of writing a fake PDF.
- `SimulatedPassThru` implements the J2534 state machine in memory for the bridge tests and
  `--bridge --simulate`. It never touches hardware and reports `backend: "simulator"` on `ping`.
- The bridge can open a device and a channel, but no protocol method exists that writes a
  message, starts a filter, issues an IOCTL or sends anything to a vehicle.

## Bridge protocol

`AudiAI.Bridge32 --bridge --simulate` speaks a versioned line protocol (one JSON object per line)
over stdin/stdout: `ping`, `open`, `close`, `connect`, `disconnect`. `BridgeClient` in
`AudiAI.Communication` starts the process, matches responses by id and times out instead of
hanging. Driver failures keep their documented J2534 status code, and unknown methods are
rejected, including anything that looks like a vehicle write.

```powershell
dotnet publish src\AudiAI.Bridge32 -c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts\bridge32
'{"v":1,"id":1,"method":"ping"}' | & artifacts\bridge32\AudiAI.Bridge32.exe --bridge --simulate
```

The simulator is used by the bridge tests and `--bridge --simulate`. The native J2534 backend
lives in the separate 32-bit `AudiAI.J2534Host --j2534` process, which is what the diagnostic
session starts; that host loads the real driver and calls `PassThruOpen`/`PassThruClose` only.
No protocol method writes a message, starts a filter, issues an IOCTL or sends anything to a
vehicle. Details in `DEVELOPMENT.md`.

## Diagnostic sessions

`InterfacesViewModel` exposes one **Anslut** button per discovered interface and one **Koppla
från** button once connected. The session manager opens at most one session per interface and
binds each session to exactly one transport:

| Interface | Transport | Open step |
| --- | --- | --- |
| J2534 | `BridgeClient` → 32-bit `AudiAI.J2534Host --j2534` → vendor DLL | `PassThruOpen`, then `PassThruClose` on disconnect |
| VAS 6154 | TCP/IP DoIP to `192.168.13.69:13400` | TCP connect, then close on disconnect |

Rules enforced by the code and tests:

- J2534 and VAS are never mixed in one session; the technology comes from the discovered
  descriptor and an unknown technology is rejected.
- Nothing connects automatically at startup. The user clicks **Anslut**.
- A failed open keeps the row disconnected and shows the real exception text; it never reports a
  false connection.
- The USB path for the VAS cable is not implemented yet (`OpenUsbAsync` throws
  `NotSupportedException`); only the DoIP/TCP path is wired.
- Only device/TCP open-close happens. There is no ECU read, no DTC request and no vehicle message.

The VAS DoIP port `13400` was not listening when checked on the test bench, so the VAS TCP path
is implemented and unit-tested against a fake listener but unverified against the cable. The
MongoosePro JLR adapter answers `PassThruOpen` (`STATUS_NOERROR`), but `PassThruConnect` against
the car has not been run.

## Next phase

The dual-interface session layer is implemented and tested. What remains before any ECU data can
be claimed:

1. package the published `AudiAI.J2534Host` folder with the app (the locator finds it during
   development, but a clean deployed build still needs the publish step above);
2. prove `PassThruConnect` against the car with the ignition on and the engine off — the JLR
   variant's ability to speak the A3 8P protocol is still unverified;
3. verify the VAS 6154 DoIP path once port `13400` answers, and implement/verify the USB path;
4. add honest crash and timeout handling when the bridge or TCP peer dies mid-session.

OBD-II reads (VIN, DTCs, supported PIDs, live data) come after that. See `DEVELOPMENT.md` for the
roadmap and its gates.
