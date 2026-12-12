# DEVELOPMENT

Technical notes for AUDI AI DIAGNOSTIC. Read `README.md` first for the product-level status.

## Architecture

```
AudiAI.App (WPF, net10.0-windows10.0.19041.0)
   |  references everything, owns DI, theming, view models
   +--> AudiAI.Communication (net10.0-windows)  discovery + bridge protocol/client
   +--> AudiAI.Vehicle       (net10.0)          profiles and sensor definitions
   +--> AudiAI.AI            (net10.0)          provider settings + placeholder
   +--> AudiAI.Storage       (net10.0)          EF Core / SQLite
   +--> AudiAI.Reporting     (net10.0)          report contract placeholder
   +--> AudiAI.Core          (net10.0)          models, interfaces, bridge wire format

AudiAI.Bridge32 (x86 console host) --> AudiAI.Communication, AudiAI.Core
AudiAI.J2534Host (x86 console host, native backend) --> AudiAI.Communication, AudiAI.Core
```

`AudiAI.J2534Host` is the host used by `J2534DiagnosticSession`. It implements `IPassThruApi`
with real P/Invoke against the vendor DLL and serves the same line protocol through
`BridgeServer`. `AudiAI.Bridge32` remains the probe/simulator host.

Rules:

- `AudiAI.Core` has no project or package references. Everything may depend on it.
- No library references WPF or the application layer.
- Hardware communication never lives in the UI project.
- `AudiAI.Communication` owns registry, PE-header, WMI and bridge-process access.
- `AudiAI.Bridge32` is the only project that runs as a 32-bit process. It contains no protocol
  logic of its own: it hosts `BridgeServer` from `AudiAI.Communication`.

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

### D9 - Two separate session transports, never mixed

A diagnostic session is bound to exactly one discovered interface. `DiagnosticSessionManager`
selects the implementation from `descriptor.Technology`:

- `J2534` → `J2534DiagnosticSession` over a `BridgeClient` that starts
  `AudiAI.J2534Host --j2534` as a 32-bit process. The session opens the device
  (`PassThruOpen`) and closes it; no channel is connected and no message is sent.
- `VAS 6154` → `Vas6154PduSession` over VW's ISO 22900-2 D-PDU API
  (`PDUAPI_VW.dll`), which drives the cable over USB. If the PDU API cannot open, the
  manager falls back to the experimental `Vas6154DiagnosticSession` USB path and finally to
  a direct TCP/IP DoIP connection to `192.168.13.69:13400`.

The manager caches one open session per interface id and refuses unknown technologies. There is
no shared transport and no fallback from one cable to the other: mixing them would make it
impossible to say which adapter produced a result. The session types are constructed inside the
manager because their constructors take transport arguments; they are deliberately **not**
DI-registered. `ValidateOnBuild` is enabled so a future unresolvable registration fails at
startup rather than at first use.

`J2534HostLocator` resolves the published host: it looks next to the app first and then walks up
towards the repository root, which is how `dotnet run` finds `artifacts\j2534host`. If nothing is
found it returns that conventional path and `BridgeClient.StartProcess` reports the missing
executable verbatim; the UI shows that error instead of pretending to be connected.

## Dual-interface sessions (Phase 3, step 2)

Implemented in commits `70cb06b`..`42d34c0` (plan base `7097520`):

- `J2534DiagnosticSession`, `Vas6154DiagnosticSession`, `IDiagnosticSessionManager` and
  `DiagnosticSessionManager`;
- `AudiAI.J2534Host` with `J2534PassThruApi` (P/Invoke, `out ushort` for J2534 `PWORD`) and
  `--probe`;
- per-interface **Anslut**/**Koppla från** in `InterfacesView.xaml`, backed by observable row
  state (`IsConnected`, `SessionText`, `CanConnect`) and a dedicated `ConnectionStatusText`.

Verification status:

| Check | Result |
| --- | --- |
| `dotnet build -c Release` | 0 warnings, 0 errors |
| `dotnet test` | 84 passed (82 `AudiAI.Tests` + 2 `AudiAI.J2534HostTests`) |
| J2534 host finds the driver and answers `PassThruOpen` | Verified earlier, `STATUS_NOERROR` |
| `PassThruConnect` against an A3 8P | **Not run** |
| VAS DoIP connect | **Not verified** (port 13400 not listening when checked) |
| VAS USB path | Now via VW's D-PDU API (`PDUAPI_VW.dll`); unit-tested with a fake API, module discovery verified against the installed DLL, read on the car still pending |
| Any vehicle message | Never sent |

Remaining hardware gates are unchanged: do not claim A3 8P communication, protocol support or
ECU data until `PassThruConnect` or DoIP has been exercised on the car. Results must be written
here with the date and the exact adapter/vehicle state.

```powershell
dotnet publish src\AudiAI.J2534Host -c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts\j2534host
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
| Driver store | one Drew package (`oem82`); the current vendor download is byte-identical, so there is no newer driver anywhere |

The architecture is correct (`0x8664`) and the signature verifies under the kernel policy
(`signtool verify /kp /c oem82.CAT dtmonpro.sys` → 0 errors), so neither bitness nor a corrupt
file is the cause. The block is the **Windows Driver Policy**.

Code Integrity, event 3077, names both the driver and the policy:

```
Requested Signing Level     4
Validated Signing Level     1
Status                      0xC0E90002
PolicyName                  Microsoft Windows Cross Certificates for Code Integrity Exceptions Policy
PolicyID                    8F9CB695-5D48-48D6-A329-7202B44607E3
```

That GUID is the enforcement half of the Windows Driver Policy introduced by the 2026 security
updates (`{784C4414-…}` is its audit half, which logged the same driver as event 3076). Only
WHCP-signed drivers and a Microsoft allow list are trusted in enforcement mode; drivers from the
expired cross-signing program are not. `dtmonpro.sys` is `sha1RSA`, signed 2013 through
VeriSign, which is exactly that category.

Two findings that remove the obvious fixes:

1. **There is no newer driver.** The current official download
   (`J2534_MongoosePro_JLR_x64.zip` from OPUS IVS, the current Drew Technologies owner) contains a
   `dtmonpro.sys` that is byte-identical to the installed one:
   `C3A5B6DBDA2EB38CF4AA46C2C1660148F4FF0B7F51D96E1BCFE6875E29C12B4A`, 33 048 bytes, 2012-09-26.
   Reinstalling or "updating" the vendor driver therefore cannot change anything.
2. **Memory integrity is not the blocker here.** HVCI is enabled on this machine, but the event
   that blocks the driver cites the Windows Driver Policy, not the vulnerable-driver blocklist.
   Turning memory integrity off would not remove the block by itself.

What can be done, in order of preference:

- **Use a WHCP-signed interface.** Nothing on the machine has to be weakened, and it is the only
  option that keeps working across updates. Check any candidate before buying:
  `Get-AuthenticodeSignature .\driver.sys | Select Status, @{n='Alg';e={$_.SignerCertificate.SignatureAlgorithm.FriendlyName}}`
  must show `sha256RSA` on a certificate issued after 2015.
- **Disable the policy** with Microsoft's documented command from an elevated terminal:
  `CiTool.exe --remove-policy "{8F9CB695-5D48-48D6-A329-7202B44607E3}"`, then restart.
  `tools\WindowsDriverPolicy.ps1` collects the evidence above and, with `-Action Remove`, runs
  exactly that command and nothing else. On some builds, including 26300, Windows answers
  `0x80070005` even when elevated; the fallback (disable Secure Boot, delete the `.cip` from the
  EFI partition, rename the copy under `CiPolicies\Reserved`) is unsupported and Windows may
  re-apply the policy with a later update. The script deliberately does not perform it.
- **Keep the policy and the old adapter.** Not possible: `AudiAI.Bridge32` cannot work around a
  driver that never loads. The J2534 DLL reaches the adapter only through `dtmonpro.sys`, and no
  user-mode code can replace it.

Separately from all of this, the adapter is a **JLR** variant. Even with a loaded driver, whether
it speaks the protocols an A3 8P needs is unverified and must not be claimed before it is tested
on the car.

Installing a kernel driver is a deliberate, user-approved action; this tooling never does it
silently. `pnputil /restart-device` and `CiTool --remove-policy` both require elevation and were
not performed.

### Manual policy removal, 2026-12-07

`CiTool.exe --remove-policy "{8F9CB695-…}"` was run from an elevated terminal and was refused with
`0x80070005`, which matches other reports for this build (26300). Because the policy is
`IsSystemPolicy: true`, Microsoft documents this as expected rather than as a bug to work around.

The owner decided to take the unsupported route anyway. Preflight first:

| Check | Result |
| --- | --- |
| Secure Boot | already **off** (`UEFISecureBootEnabled = 0`) |
| BitLocker on `C:` | **Fully decrypted**, protection off — no recovery key at risk |
| ESP copy | `\EFI\Microsoft\Boot\CiPolicies\Active\{8F9CB695-…}.CIP` |
| Windows copy | `…\CodeIntegrity\CiPolicies\Reserved\{8F9CB695-…}.cip` |

Both files were byte-identical (SHA-256 `209DB379926121029A566F71C1B2EED1B2C7611AC7CC32A6F26752E89F9A2CE4`,
196 494 bytes) and were copied to `artifacts\driverpolicy-backup\` before anything changed.

Then:

1. the enforcement copy on the EFI system partition was deleted;
2. the copy under `CiPolicies\Reserved` was renamed to `.cip.disabled`. The first attempt failed
   with access denied: `TrustedInstaller` owns the file and grants Administrators only
   `ReadAndExecute`. `takeown /f … /a` followed by `icacls … /grant *S-1-5-32-544:(F)` allowed the
   rename.

Outcome: the policy is no longer on disk anywhere Windows loads it from. This is unsupported,
weakens a system-wide protection (every legacy cross-signed driver becomes loadable again), and
Windows may re-apply the policy with a later update. To undo it, copy the two `.cip` files back and
restart.

After the restart (2026-12-07 23:57) the driver loads and the adapter is reachable:

```
Get-PnpDevice …   Status OK, DEVPKEY_Device_ProblemCode = 0
Code Integrity    no 3077 since boot; 3076 (audit, allowed) only
```

```powershell
& artifacts\bridge32\AudiAI.Bridge32.exe --probe "C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll"

  LoadLibrary      : OK
  exports          : all core J2534 functions present
  PassThruOpen     : 0 [STATUS_NOERROR] deviceId=1
  PassThruClose    : 0 [STATUS_NOERROR]
  result           : ADAPTER PRESENT (no channel opened)
```

The J2534 DLL path is under `Program Files (x86)`; the first probe attempt used the wrong root and
reported `FILE MISSING`.

What this proves: the policy was the blocker, the driver starts, the 32-bit host can open and close
the device, and no vehicle traffic was needed for that. What it does **not** prove: that the
adapter speaks the protocol an A3 8P needs, or that any ECU answers. `PassThruConnect` has not been
called against the car, and the device is the JLR variant. The next test is a connect attempt with
the ignition on and the engine off, from the native backend that is still to be implemented.

### VAS 6154 (2026-12-08)

A VAS 6154A was connected by USB. It enumerates as a USB RNDIS network adapter, not as a J2534 device:

```
Device    USB\VID_103A&PID_6154\111111
Friendly  VAS6154 (USB)
Class     Net
Service   usbrndis6
Driver    ACTIA I+ME GmbH, oem77.inf, 1.0.0.0 (2005-07-24)
Problem   0
IP        192.168.13.240/24
Device på nätet: 192.168.13.69 svarar på ping, tcp/13400 (DoIP) lyssnar inte
```

Volkswagens egna PDU API finns installerat (`C:\Program Files\VW_PDUAPI_OE`, `C:\Program Files (x86)\VCTool\PDU-APIs\...`, `C:\ProgramData\Volkswagen\VW_D_PDU_API_*` med `PDUAPI_VW.dll`, `PduProtocolLayer.J2534.exe` osv.), så det finns en leverantörsgodkänd väg till kabeln om fas 5 skulle vilja använda den. Den vägen är inte utvärderad av den här appen ännu.

`Vas6154Detector` matchar nu också på hårdvaru-id `VID_103A&PID_6154` utöver visningsnamnet, så kabeln rapporteras som `DevicePresent` även om den visas som en generisk "USB-enhet". Kommunikation är inte påstådd — bara att enheten finns.

### VAS 6154 via VW D-PDU API (2026-12-12)

Kabeln kan nås via Volkswagens ISO 22900-2 D-PDU API (`PDUAPI_VW.dll`). Det är nu appens första väg
för VAS 6154:

- `PduApi` binder de dokumenterade exporterna (`PDUConstruct` … `PDUCancelComPrimitive`) med
  `NativeLibrary` och `__stdcall`-delegater; `PduApiLocator` letar i `AUDI_PDUAPI_DLL`,
  `C:\Program Files\VW_PDUAPI_OS` och VCTool-installationen.
- `Vas6154PduSession` väljer VAS6154-modulen, skapar en ISO-TP-ComLogicalLink på pinnarna 6/14
  (500 kbit/s enligt MDF-standarden), sätter `CP_CanPhysReqId`/`CP_CanRespUSDTId` och skickar
  endast läsande tjänster: OBD 01/02/09 samt UDS `0x22` och `0x19 0x02`. Allt annat avvisas lokalt
  utan trafik. En tidsgräns avbryter ComPrimitive och rapporteras som fel.
- Moduluppräkningen är verifierad mot den installerade DLL:en (endast `PDUConstruct`/
  `PDUGetModuleIds`/`PDUDestruct`, ingen anslutning till bilen). Själva läsningen i bilen återstår;
  testerna använder en fake-API.

## Bridge protocol (Phase 3, step 2; v3 for Phase 5)
The 64-bit application and the 32-bit J2534 host talk over the child process's stdin/stdout:

- one JSON object per line, UTF-8, no BOM;
- one response line per request line, in order, echoing the request `id`;
- stdout carries only protocol lines; diagnostics go to stderr;
- `v` is the protocol version. Version 3 is the current version. It is additive: `ping`, `open`,
  `close`, `connect`, `disconnect`, `obdRequest` and `batteryVoltage` keep their v2 shapes, and
  `udsRequest` is new. Both sides reject any other version instead of guessing.

Request and response shapes:

```json
{"v":3,"id":2,"method":"open","params":{}}
{"v":3,"id":2,"ok":true,"result":{"deviceId":1}}
{"v":3,"id":3,"ok":false,"error":{"code":"PassThruError","message":"ERR_DEVICE_NOT_CONNECTED","j2534Status":8}}
```

| Method | Params | Result | Purpose |
| --- | --- | --- | --- |
| `ping` | none | `pong`, `protocol`, `backend` | Health check and backend name |
| `open` | optional `deviceName` | `deviceId` | `PassThruOpen` |
| `close` | `deviceId` | `closed` | `PassThruClose` |
| `connect` | `deviceId`, `protocol`, `baud` | `channelId` | `PassThruConnect` |
| `disconnect` | `deviceId`, `channelId` | `disconnected` | `PassThruDisconnect` |
| `obdRequest` | `channelId`, `data` (hex) | `data` (hex) | Mode 01–09 read request |
| `udsRequest` | `channelId`, `data` (hex), optional `canId` (default 0x7E0), optional `timeoutMs` (default 1000) | `data` (hex) | Read-only UDS on `canId`; the response is read from `canId + 8` |
| `batteryVoltage` | `deviceId` | `millivolts` | Read-only `READ_VBATT` |

Safety properties enforced by code and tests:

- there is no method that clears codes, writes data, starts an actuator, opens a security session
  or performs routine control;
- `udsRequest` only transports the payload the caller supplies. The app encodes exactly two read
  services (`0x22 ReadDataByIdentifier` and `0x19 0x02 ReadDtcByStatusMask`) and refuses
  `0x10`/`0x14`/`0x27`/`0x2E`/`0x31` locally, before anything is sent;
- any unknown method (including names that look like vehicle writes) is rejected with
  `UnknownMethod`;
- malformed JSON produces `InvalidRequest` and the loop keeps running;
- driver failures keep their documented J2534 status (`PassThruError` + `j2534Status`), so
  `8` still means "no adapter" rather than a generic failure.

`BridgeClient` (in `AudiAI.Communication`) starts the process, serialises concurrent requests,
matches response ids, enforces a timeout (10 s by default) and owns the process: closing stdin
ends the loop, and a wedged process is killed on dispose.

`SimulatedPassThru` is the in-memory backend used by the tests and by
`AudiAI.Bridge32 --bridge --simulate`. It follows the same state machine: an open device is
required before `connect`, the protocol must be `iso15765` or `iso9141`, the baud rate must be
250 000 or 500 000, and every failure uses the documented status code. It answers OBD-II reads
and, for the simulated ECUs `0x7E0` (engine) and `0x7E1` (gearbox), read-only UDS:
`22 F1 90` returns a VIN, `19 02 xx` returns one stored DTC, an unknown DID is
`7F 22 31` and any write/session service is `7F <svc> 11`. An address outside those two stays
silent, so "no answer" is never invented.

```powershell
dotnet publish src\AudiAI.Bridge32 -c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts\bridge32

# Interactive: type one JSON request per line, Ctrl+Z then Enter to end the stream.
& artifacts\bridge32\AudiAI.Bridge32.exe --bridge --simulate

# Or pipe a request file through it.
Get-Content requests.jsonl | & artifacts\bridge32\AudiAI.Bridge32.exe --bridge --simulate
```

The native backend (`--bridge` without `--simulate`) is deliberately not implemented yet: it
returns exit code 3 and writes an explanation to stderr rather than pretending to talk to a
vehicle.

## AI-mekaniker (Phase 7)

Arkitektur: deterministisk `RuleBasedAiMechanic` i `AudiAI.AI` äger hypoteser, styrka och bevis.
`DiagnosticSnapshotService` i `AudiAI.Communication` läser VIN/DTC/livedata via befintlig
`LiveDataService` (samma serialiserings-gate). WPF-sidan visar resultat; en valfri
OpenAI-kompatibel klient (`OpenAiCompatibleAiMechanic`) får bara formulera om regelmotorns
hypoteser.

Säkerhet:
- Ingen fordonstjänst: AI producerar text, aldrig kommandon.
- Ingen automatisk analys: snapshot hämtas först på knapptryck.
- Inga påhittade värden: okänd DTC → generisk post; saknad livedata → "underlag saknas".
- VIN i snapshot för visning, men saneras bort från LLM-prompten.
- API-nyckel läses endast från miljövariabel (`AUDI_AI_API_KEY_ENV`, default `AUDI_AI_OPENROUTER_KEY`), loggas aldrig, sparas aldrig, skickas aldrig i prompten.
- LLM-kontrakt: returnerar `{summary, hypotheses[{id, reasoning, nextChecks}]}`. `id` måste matcha baseline; okända id:n kastas. Alla DTC-koder i svaret måste finnas i requesten.
- Kostnad: regelmotorn alltid gratis/offline. LLM-anrop sker endast vid aktivt val (kryssruta + knapp). Lokalt Ollama kostar noll per anrop; moln kostar per token (modellberoende).

Verifiering: alla regler tester mot fakes; LLM-validering testas med fake HTTP-handler.

## Testing

```powershell
dotnet test tests\AudiAI.Tests\AudiAI.Tests.csproj -c Release
```

The full suite, no hardware required. They cover:

- J2534 classification for missing drivers, wrong bitness, unknown architecture and ordering;
- PE header reading, including managed assemblies and non-PE files;
- VAS 6154 detection with and without a matching device;
- discovery aggregation (J2534 entries plus VAS last);
- vehicle profile validity, absence of invented support and VIN, PID honesty, decoding maths;
- SQLite migrations and persistence of a session with DTC and measurement;
- view model behaviour, including "never report Connected";
- read-only UDS: ISO-TP addressing per ECU, bridge `udsRequest`, VIN/DTC parsing, negative
  responses (NRC), timeout, the rule that write services never leave the app, one-request-at-a-time
  serialisation, and the local refusal of write services on both transports;
- live charts: history only from live readings, ring buffer capped at 120 points, chart rebuilt
  when the selected sensor changes;
- placeholder services refusing to fabricate output;
- the bridge protocol: ping/open/connect/disconnect, wrong version, malformed JSON, missing
  parameters, unknown methods, J2534 error mapping and the rule that no write method exists;
- the client: framing over a real stream pair, concurrency, id matching, response version
  validation, timeout and closed-connection handling;
- an opt-in real-process test: set `AUDIAI_BRIDGE32_EXE` to the published bridge and the client
  starts it, completes the open/connect/disconnect/close round trip and shuts it down.

Tests use fakes for the registry, filesystem, PE probe and PnP enumerator, and a real in-memory
pipe for the bridge. They never touch real hardware and never load a vendor DLL.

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
| 3 | 32-bit bridge protocol (done), native J2534 backend, UI connect button, timeouts | Works against the simulator, then against an attached adapter with ignition on and engine off |
| 4 (done) | OBD-II read-only: VIN, ECU id, DTCs, PIDs, live data (UI klar 2026-12-11: Livedata-sida + VIN/DTC på OBD-II-vyn; väntar verifiering mot riktig bil) | Verified on the actual A3 8P |
| 5 (read-only del klar) | UDS read-only: VIN 0xF190 och DTC 0x19 0x02 på Diagnostik-sidan (UI klar 2026-12-11; ECU-adresser/DIDs är vanliga VAG-värden och väntar on-car-verifiering) | Verified UDS answers on the actual A3 8P; VW PDU API only through a documented, authorised path |
| 6 (done) | Live-graf på Livedata-sidan med ringbuffert per sensor, max 120 punkter (UI klar 2026-12-11) | Data source verified on the car in Phase 4/5 |
| 7 (klar) | AI-mekaniker: offline regelbaserad analys (misfire, mager blandning, katalysator, termostat, EVAP, tomgång, generiska koder), valfri AI-formulering (OpenAI-kompatibel endpoint – moln eller lokal Ollama/LM Studio), opt-in per analys, VIN skickas aldrig till extern leverantör | Regelbaserad engine testad mot simulator/fakes, LLM-lagret validerar id-konsistens och DTC-validering; on-car-gate kvarstår |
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
