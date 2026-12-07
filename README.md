# AUDI AI DIAGNOSTIC

A Windows workshop application for read-only vehicle diagnostics with an AI-assisted fault
analysis layer. The first supported vehicle is an **Audi A3 8P, model year 2007, 1.6 MPI (BGU),
manual transmission**.

> **Status: Phase 1 complete; Phase 3 in progress.** The application starts, discovers installed
> diagnostic interfaces, stores its data and can talk to the 32-bit bridge through a versioned
> protocol (simulator backend). It does **not** talk to a vehicle yet, and it never will unless the
> communication layer is implemented and verified in a later phase.

## What works today

| Area | State |
| --- | --- |
| WPF shell, dark workshop theme, sidebar navigation | Working |
| Audi A3 8P / 1.6 MPI BGU vehicle profile with 14 sensor definitions | Working |
| J2534 discovery across the 64-bit **and** 32-bit registry views | Working |
| J2534 driver architecture check from the PE header (no DLL is loaded) | Working |
| VAS 6154 detection through USB / Plug and Play | Working |
| 32-bit bridge probe: loads a J2534 driver, checks exports, calls `PassThruOpen`/`Close` | Working — the attached adapter answers `STATUS_NOERROR` (no channel, no vehicle traffic) |
| 32-bit bridge protocol: `ping`/`open`/`connect`/`close` over JSON lines, with timeout and error mapping | Working against the simulator |
| SQLite database created by EF Core migration | Working |
| File logging (`%LOCALAPPDATA%\AudiAIDiagnostic\logs`) | Working |
| Automated tests | 59 passing |
| OBD-II communication, fault code reading, live data | **Not implemented** (Phase 4) |
| VAG-specific diagnostics | **Not implemented** (Phase 5) |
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
dotnet test tests\AudiAI.Tests\AudiAI.Tests.csproj -c Release
dotnet run --project src\AudiAI.App
```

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
| VAS 6154 | usbrndis6 (ACTIA I+ME) | USB/RNDIS | Connected: `USB\VID_103A&PID_6154\111111`, `192.168.13.240`, enhet på `192.168.13.69`. Inte en J2534-enhet — DoIP-kabel, kommunikation inte verifierad (fas 5). |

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
  AudiAI.Communication/  read-only J2534/VAS discovery and the bridge protocol/client
  AudiAI.Vehicle/        vehicle profiles, sensor catalogue, profile validation
  AudiAI.AI/             AI provider settings and the not-configured placeholder
  AudiAI.Storage/        EF Core DbContext, entities, migrations
  AudiAI.Reporting/      report contract placeholder
  AudiAI.Bridge32/       x86 helper host: driver probe and bridge protocol server
tests/
  AudiAI.Tests/          xUnit tests for discovery, profiles, storage, view models and the bridge
tools/
  WindowsDriverPolicy.ps1  diagnoses (and optionally disables) the 2026 driver-signing policy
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

The native backend (`--bridge` without `--simulate`) is not implemented yet; it exits with code 3
instead of pretending to talk to a vehicle. Details in `DEVELOPMENT.md`.

## Next phase

The protocol and simulator are done, and the attached adapter now opens (`STATUS_NOERROR`). Three
things remain in Phase 3:

1. implement the native J2534 backend behind `IPassThruApi` (load the driver, `PassThruOpen`,
   `PassThruConnect`) and select it with `--bridge`;
2. add a connect button and honest per-interface status in the UI, with crash and timeout
   handling when the bridge process dies;
3. prove `PassThruConnect` against the car with the ignition on and the engine off — the JLR
   variant's ability to speak the A3 8P protocol is still unverified.

OBD-II reads (VIN, DTCs, supported PIDs, live data) come after that. See `DEVELOPMENT.md` for the
roadmap and its gates.
