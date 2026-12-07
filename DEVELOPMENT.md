# DEVELOPMENT

Technical notes for AUDI AI DIAGNOSTIC. Read `README.md` first for the product-level status.

## Architecture

```
AudiAI.App (WPF, net10.0-windows10.0.19041.0)
   |  references everything, owns DI, theming, view models
   +--> AudiAI.Communication (net10.0-windows)  read-only discovery
   +--> AudiAI.Vehicle       (net10.0)          profiles and sensor definitions
   +--> AudiAI.AI            (net10.0)          provider settings + placeholder
   +--> AudiAI.Storage       (net10.0)          EF Core / SQLite
   +--> AudiAI.Reporting     (net10.0)          report contract placeholder
   +--> AudiAI.Core          (net10.0)          models + interfaces, no dependencies

AudiAI.Bridge32 (x86 console host) --> AudiAI.Core only
```

Rules:

- `AudiAI.Core` has no project or package references. Everything may depend on it.
- No library references WPF or the application layer.
- Hardware communication never lives in the UI project.
- `AudiAI.Communication` owns registry, PE-header and WMI access.

## Decisions

### D1 - 64-bit UI with a 32-bit bridge

Every J2534 driver installed on the development machine is x86, and the 64-bit registry view
contains no PassThru providers at all. A 64-bit process cannot load a 32-bit driver, so:

- the UI stays 64-bit;
- `AudiAI.Bridge32` exists as a separate x86 host (9th project, a deliberate deviation from the
  eight-project brief) and will own `PassThruOpen`/`PassThruConnect` from Phase 3;
- Phase 1 only reads the PE header, which is safe from any bitness.

Cost if wrong: if the bridge is never wired up, 32-bit adapters cannot be used.

### D2 - `net10.0-windows10.0.19041.0` for the WPF app

LiveCharts2 2.2.0 depends on `SkiaSharp.Views.WPF` 3.119.2, which only ships a
`net8.0-windows10.0.19041` asset next to .NET Framework. Targeting plain `net10.0-windows`
(Windows 7 floor) makes NuGet fall back to .NET Framework assets and raises NU1701. Raising the
Windows floor is the honest fix; suppressing the warning would not be.

Cost if wrong: the app requires Windows 10 2004+; irrelevant for the target Surface Pro 7 / Win 11.

### D3 - Managed images are not classified as native drivers

An AnyCPU managed assembly also carries machine type `I386`. Treating that as "x86" would
mislabel it. `PeBitnessProbe` returns `Unknown` for any image with a COR header; J2534 vendor
drivers are native. This was caught by a failing test and fixed.

### D4 - Discovery never claims a connection

`InterfaceAvailability` separates `DriverReady` (DLL present and loadable) and `DevicePresent`
(USB device visible) from `Connected` (verified live communication). Phase 1 cannot set
`Connected`, and a test asserts that.

### D5 - No invented vehicle data

`SensorDefinition` describes decoding only. Every sensor ships as
`SensorSupportState.Unknown` until the OBD-II support bitmap is read from the car. Misfire
counters are marked as Mode 06 data, not a Mode 01 PID. The profile has no VIN because none has
been read.

### D6 - Placeholders refuse instead of pretending

The AI and reporting stubs return "not available" results. Nothing writes a report that looks
real, and the AI never produces advice without a configured provider.

### D7 - Swedish UI, localization deferred

All user-facing strings are Swedish, inline. Extracting them to `.resx`/satellite assemblies is
Phase 8 work; adding the machinery now would not be exercised by a second language.

### D8 - Database location and migrations

The database lives in `%LOCALAPPDATA%\AudiAIDiagnostic\audi-ai-diagnostic.db`, never next to the
executable. `AudiAiDbContextFactory` provides a design-time factory so migrations can be created
without starting WPF.

```powershell
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet ef migrations add <Name> --project src\AudiAI.Storage --startup-project src\AudiAI.Storage --output-dir Migrations
```

## Bridge probe (Phase 3, step 1)

No x86 shared runtime is installed on the development machine, so the bridge is published
self-contained:

```powershell
dotnet publish src\AudiAI.Bridge32 -c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts\bridge32
artifacts\bridge32\AudiAI.Bridge32.exe --probe "<vendor>.dll" [--no-open]
```

The probe loads the DLL, verifies the documented PassThru exports and calls
`PassThruOpen`/`PassThruClose` only. It never connects a channel, never writes a message and
never sends anything to a vehicle. Do not run it while ODIS or VCDS is open.

Verified on 2026-12-07, all three J2534 registrations on this machine:

| Driver | Load | Core exports | PassThruOpen |
| --- | --- | --- | --- |
| `monpj432.dll` (MongoosePro JLR) | OK | complete | `8 ERR_DEVICE_NOT_CONNECTED`, vendor: "No MongoosePro's detected" |
| `spxvci32.dll` (SPX-MVCI) | OK | complete | `8 ERR_DEVICE_NOT_CONNECTED`, vendor: "Could not establish connection with device" |
| `ComTol32.dll` (DENSO TIS) | OK | complete | `8 ERR_DEVICE_NOT_CONNECTED` |

Conclusion: the 32-bit host path works and all three drivers load and expose the full J2534
surface. No adapter was physically attached at test time. This is a driver test, not a vehicle
test, and no protocol or PID claim follows from it.

### Adapter hardware status (2026-12-07)

The MongoosePro JLR adapter was then attached. Windows detects it:

```
Device    USB\VID_18E1&PID_0104\AOLHE0000003666A
Friendly  MongoosePro JLR J2534 Interface
Status    Error / CM_PROB_DRIVER_FAILED_LOAD (code 39)
Service   dtmonpro
System    The driver \Driver\dtmonpro failed to load. Status: 0xC000026C
```

The kernel function driver never starts, so `PassThruOpen` keeps returning
`8 ERR_DEVICE_NOT_CONNECTED` even though the hardware is present.

Evidence about the installed driver package:

| Property | Value |
| --- | --- |
| INF | `oem82.inf`, `DriverVer=09/26/2012,1.1.0.0` |
| Binary | `C:\Windows\System32\drivers\dtmonpro.sys`, 33 048 bytes, PE machine `0x8664` (x64) |
| Signature | Authenticode valid, but the signer certificate expired 2015-09-18 |
| Framework | KMDF 1.9 (`WdfCoInstaller01009.dll` is shipped with the package) |
| Driver store | only one Drew package is staged, so no newer version is available locally |

This is a 2012-era driver on Windows 11 build 26300. The architecture is correct and the file is
intact, which rules out the two easy explanations; what remains is an incompatible or blocked
driver load. `AudiAI.Bridge32` cannot work around it — the J2534 DLL talks to the adapter through
`dtmonpro.sys`, and no user-mode code can replace that.

Required fix: install a current Drew Technologies driver for the MongoosePro JLR (the version
bundled with current JLR SDD/Pathfinder software, or from Drew's support channel). After the
device shows no problem in Device Manager, re-run `AudiAI.Bridge32 --probe` and expect
`STATUS_NOERROR` instead of code 8.

Installing a kernel driver is a deliberate, user-approved action; this tooling never does it
silently. `pnputil /restart-device` also requires elevation and was not performed.

## Testing

```powershell
dotnet test tests\AudiAI.Tests\AudiAI.Tests.csproj -c Release
```

38 tests, no hardware required. They cover:

- J2534 classification for missing drivers, wrong bitness, unknown architecture and ordering;
- PE header reading, including managed assemblies and non-PE files;
- VAS 6154 detection with and without a matching device;
- discovery aggregation (J2534 entries plus VAS last);
- vehicle profile validity, absence of invented support and VIN, PID honesty, decoding maths;
- SQLite migrations and persistence of a session with DTC and measurement;
- view model behaviour, including "never report Connected";
- placeholder services refusing to fabricate output.

Tests use fakes for the registry, filesystem, PE probe and PnP enumerator. They never touch real
hardware and never load a vendor DLL.

## Adding a vehicle profile

1. Add a static factory in `AudiAI.Vehicle` returning a `VehicleProfile`.
2. Reuse `ObdSensorCatalogue` or add definitions; leave `Support` as `Unknown`.
3. Run `VehicleProfileValidator` in a test and assert the profile has no errors.
4. Register the profile in `App.ConfigureServices`.

## Adding an interface

1. Implement discovery in `AudiAI.Communication` behind an abstraction (registry, PnP, file).
2. Emit `DiagnosticInterfaceDescriptor`; never set `Connected` without a verified exchange.
3. Add tests using the existing fakes.
4. Register the discovery component in `App.ConfigureServices`.

## Logging

Serilog writes to `%LOCALAPPDATA%\AudiAIDiagnostic\logs\audi-ai-YYYYMMDD.log` with 14-day
retention. Unhandled dispatcher exceptions are logged as Fatal and shown to the user once.

## Roadmap and gates

| Phase | Scope | Gate before moving on |
| --- | --- | --- |
| 1 (done) | Solution, dashboard, vehicle profile, discovery | Release build 0 warnings, all tests green, app launches |
| 2 | Interface status details, persisted interface history | Discovery still cannot claim `Connected` |
| 3 | 32-bit bridge, `PassThruOpen`/`Connect`, timeouts | Works against a simulator, no real vehicle required yet |
| 4 | OBD-II read-only: VIN, ECU id, DTCs, PIDs, live data | Verified on the actual A3 8P |
| 5 | VAG-specific functions after protocol verification | Documented, authorised API only |
| 6 | Live charts | Data source verified in Phase 4 |
| 7 | AI mechanic with ranked hypotheses and Swedish explanations | AI cannot emit commands; human approval for tools |
| 8 | History, PDF reports, localization | Reports contain only recorded data |

## Known constraints

- ODIS is installed at `C:\Program Files\OE` but is never inspected, modified or automated.
- ODIS Service was not found in the Program Files roots; this remains unverified.
- No public ODIS SDK is assumed.
- VAS 6154 is not attached at the time of writing, so its driver path and USB identity are
  unverified.
- `SPX-MVCI` was found through the J2534 registry, but it is not proven to be the VAS 6154
  driver stack.
- No real vehicle has been connected. Any statement about an A3 8P must wait for Phase 4.
