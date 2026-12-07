# AUDI AI DIAGNOSTIC

A Windows workshop application for read-only vehicle diagnostics with an AI-assisted fault
analysis layer. The first supported vehicle is an **Audi A3 8P, model year 2007, 1.6 MPI (BGU),
manual transmission**.

> **Status: Phase 1 complete.** The application starts, discovers installed diagnostic
> interfaces and stores its data. It does **not** talk to a vehicle yet, and it never will unless
> the communication layer is implemented and verified in a later phase.

## What works today

| Area | State |
| --- | --- |
| WPF shell, dark workshop theme, sidebar navigation | Working |
| Audi A3 8P / 1.6 MPI BGU vehicle profile with 14 sensor definitions | Working |
| J2534 discovery across the 64-bit **and** 32-bit registry views | Working |
| J2534 driver architecture check from the PE header (no DLL is loaded) | Working |
| VAS 6154 detection through USB / Plug and Play | Working |
| 32-bit bridge probe: loads a J2534 driver, checks exports, calls `PassThruOpen`/`Close` | Working (no channel, no vehicle traffic) |
| SQLite database created by EF Core migration | Working |
| File logging (`%LOCALAPPDATA%\AudiAIDiagnostic\logs`) | Working |
| Automated tests | 38 passing |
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
| VAS 6154 | - | - | Not connected (no PnP device) |

"0 of 4 ready" is therefore the honest result: every installed J2534 driver is 32-bit and cannot
be loaded into the 64-bit UI process. `AudiAI.Bridge32` is the x86 host for them.

The bridge was published self-contained for `win-x86` and used to probe all three drivers
(`--probe <dll>`). Each one loaded, exposed the complete documented J2534 export set, and answered
`PassThruOpen` with `8 ERR_DEVICE_NOT_CONNECTED` — no adapter was physically attached at test
time. This proves the 32-bit path works; it does **not** prove any vehicle communication.
Details and the exact vendor messages are in `DEVELOPMENT.md`.

When the MongoosePro JLR adapter was attached, Windows detected it but reported code 39
(`CM_PROB_DRIVER_FAILED_LOAD`): the 2012-era `dtmonpro.sys` does not start on Windows 11. Until a
current Drew Technologies driver is installed, the adapter cannot be used even though the J2534
DLL loads correctly. See "Adapter hardware status" in `DEVELOPMENT.md`.

Note that the installed Drew Technologies adapter is **MongoosePro JLR**, not the VAG variant.
Whether it can communicate with an A3 8P is unverified and must not be claimed before it is
tested on the car.

## Repository layout

```
AudiAIDiagnostic.sln
src/
  AudiAI.App/            WPF shell, MVVM view models, views, theme, settings
  AudiAI.Core/           domain models and all transport interfaces (no dependencies)
  AudiAI.Communication/  read-only J2534 and VAS 6154 discovery
  AudiAI.Vehicle/        vehicle profiles, sensor catalogue, profile validation
  AudiAI.AI/             AI provider settings and the not-configured placeholder
  AudiAI.Storage/        EF Core DbContext, entities, migrations
  AudiAI.Reporting/      report contract placeholder
  AudiAI.Bridge32/       x86 helper host with a J2534 driver probe (Phase 1/3)
tests/
  AudiAI.Tests/          xUnit tests for discovery, profiles, storage and view models
```

## What is simulated

Nothing is simulated as if it were real. The only non-live components are clearly labelled
placeholders:

- `UnavailableAiMechanicService` returns "not activated in this phase".
- `UnavailableReportGenerator` returns a failure instead of writing a fake PDF.
- `AudiAI.Bridge32` can load a driver and open/close the device, but it never connects a
  channel, never writes a message and never sends anything to a vehicle.

## Next phase

Implement the bridge protocol and a simulator: versioned JSON over stdin/stdout, `PassThruConnect`
and `PassThruDisconnect` behind `IPassThruApi`, timeouts, error mapping and process-lifecycle
handling. Prove the full round trip against the simulator first, then against a physically
attached adapter with the ignition on and the engine off. OBD-II reads (VIN, DTCs, supported PIDs,
live data) come after that. See `DEVELOPMENT.md` for the roadmap and its gates.
