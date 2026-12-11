# Fas 4 – Livedata: Implementationsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** En ny "Livedata"-sida som pollar alla Mode 01-PIDs i katalogen var 2:a sekund över befintlig J2534/VAS-kedja (read-only, serialiserat), plus VIN/DTC-knappar på OBD-II-vyn — så att fas 4 får en verifierad livedata-källa.

**Architecture:** `LiveDataService` (AudiAI.Communication, samma gate-mönster som `BatteryVoltageService`) blir den enda serialiserade read-only-OBD-II-tjänsten och ersätter döda `ObdIIService`. Core får numeriska special-PID-decoders; textmappning bor i App. Simulatorn svarar på hela katalogen så allt är testbart utan bil.

**Tech Stack:** .NET 10, WPF + CommunityToolkit.Mvvm, xUnit, ISO 15765-2 via J2534-brygga (32-bitars host), sv-SE-strängar.

**Spec:** `docs/superpowers/specs/2026-12-11-fas4-livedata-design.md` (godkänd, inkl. builder-check-beslut i §11)

## Global Constraints

- Endast läsning: inga Mode 04, ingen ECU-programmering/kodning/aktivering/security access, ingen Battery Adaptation.
- Ingen ny transport och inga bryggprotokolländringar (v2 ligger kvar). All trafik via befintlig `IOBDIIClient` (`SessionObdIIClient`) — ansluter bara till redan öppen session; ingen session → `Disconnected` utan någon trafik.
- Alla förfrågningar serialiserade via en `SemaphoreSlim(1,1)` — aldrig parallella förfrågningar på samma kanal.
- Aldrig stale-värden: `Value` sätts bara vid `Live`; UI visar "–"/"N/A" annars. Pollingen stoppas vid frånkoppling och när man navigerar bort från sidan.
- `AudiAI.Core` har inga projekt-/paketreferenser. `TreatWarningsAsErrors=true` → Release-bygge måste ge 0 varningar.
- VAS 6154-kompabilitet följer av att allt går via `IOBDIIClient` (timeout → `Error`).
- Svenska UI-strängar. En session i taget; J2534 och VAS blandas aldrig; ingen auto-connect.
- Varje task: skriv test först (fail), implementera, kör test (pass), bygg, commit.

## Review Focus

1. **Frånkoppling mitt i polling** – brickor måste rensas till "–"/Frånkopplad, aldrig visa gammalt värde. Test: `LiveDataViewModelTests.SessionClosesMidPolling_ClearsTiles`.
2. **Negativt svar per PID** (7F 01 31) → "Stöds ej", resten av batchen fortsätter. Test: `LiveDataServiceTests.ReadSensors_MixedUnsupported_OnlyThatSensorUnsupported`.
3. **Serialisering** – 5 parallella `ReadSensorsAsync` får max 1 samtidig send. Test: `LiveDataServiceTests.Read_NeverRunsParallelRequests`.
4. **Special-PIDs** (0x14 två byte, 0x26 A×3, 0x03/0x1C lookup) avkodas rätt; fel antal byte kastar. Test: `LivePidDecodeTests`.
5. **Simulatorn täcker hela katalogen** – varje katalog-PID får positivt svar som avkodas inom [Minimum, Maximum]. Test: `SimulatedEcuCatalogueTests`.

---

### Task 1: Core – läsningsmodeller och special-PID-avkodning

**Files:**
- Create: `src/AudiAI.Core/Models/ReadingStatus.cs` — `public enum ReadingStatus { Live, Disconnected, Unsupported, Error }`
- Create: `src/AudiAI.Core/Models/ReadResult.cs` — `public sealed record ReadResult<T>(ReadingStatus Status, T? Value, string Message)` med static factories `Live(T)`, `Disconnected()`, `Unsupported(string)`, `Error(string)`
- Create: `src/AudiAI.Core/Models/LiveSensorReading.cs` — record med `Key, DisplayName, Unit, int? ObdPid, ReadingStatus Status, double? Value, string Message, DateTimeOffset ReadAtUtc` + static `FromSensor(SensorDefinition sensor, ReadResult<double> result)`
- Create: `src/AudiAI.Core/ObdII/ObdPidDecode.cs` — `public enum ObdPidDecode { Linear, O2SensorVoltage, LookupByte, FuelPressureRel }`
- Modify: `src/AudiAI.Core/Models/SensorDefinition.cs` — lägg till `public ObdPidDecode Decode { get; init; } = ObdPidDecode.Linear;` (using AudiAI.Core.ObdII)
- Modify: `src/AudiAI.Core/ObdII/ObdIIProtocol.cs` — lägg till `public static double DecodeSensorValue(SensorDefinition sensor, byte[] data)`: växlar på `sensor.Decode` — Linear → befintlig `DecodePidValue(data, sensor.Scale, sensor.Offset)`; O2SensorVoltage → minst 2 byte annars `ObdIIProtocolException`, returnera `data[1] * 0.005`; LookupByte → minst 1 byte, returnera `data[0]`; FuelPressureRel → minst 1 byte, returnera `data[0] * 3.0`. Kasta `ObdIIProtocolException` om `sensor.ObdPid` är null eller data tom.
- Test: `tests/AudiAI.Tests/ObdII/LivePidDecodeTests.cs`

**Interfaces:**
- Produces: `ReadingStatus`, `ReadResult<T>`, `LiveSensorReading`, `ObdPidDecode`, `SensorDefinition.Decode`, `ObdIIProtocol.DecodeSensorValue(SensorDefinition, byte[])`

- [ ] **Step 1: Skriv LivePidDecodeTests (fail)** — O2 två byte [0x80,0x64] → 0.5; O2 en byte kastar; LookupByte [0x02] → 2; FuelPressureRel [0x1E] → 90; linjär 0x0C [0x0B,0x2B] scale 0.25 → 714.75; tom data kastar; null ObdPid kastar.
- [ ] **Step 2: Kör testen, verifiera FAIL**
- [ ] **Step 3: Implementera** modellerna + `DecodeSensorValue` enligt ovan.
- [ ] **Step 4: Kör testen, verifiera PASS + `dotnet build AudiAI.Core -c Release` 0 varningar**
- [ ] **Step 5: Commit** `feat: core-modeller för livedata + special-PID-avkodning`

### Task 2: Katalog – Decode-märkning + nya PIDs

**Files:**
- Modify: `src/AudiAI.Vehicle/ObdSensorCatalogue.cs` — sätt `Decode`: 0x03 → LookupByte, 0x14/0x15 → O2SensorVoltage, 0x1C → LookupByte, 0x26 → FuelPressureRel. Lägg till: 0x04 `engine.load` "Beräknad motorbelastning" % scale 100/255; 0x0E `engine.timing.advance` "Tändförställning" ° scale 0.5 offset -64; 0x21 `diagnostics.distance.mil` "Sträcka med tänd MIL" km scale 1; 0x46 `ambient.air.temperature` "Omgivningslufttemperatur" °C offset -40; 0x51 `fuel.type` "Bränsletyp" "typ" Decode LookupByte.
- Modify: `tests/AudiAI.Tests/Vehicle/ObdSensorCatalogueTests.cs` — alla ObdPid inom 1..0xFF; special-PIDs har rätt Decode; nya nycklar finns.

- [ ] **Step 1: Utöka ObdSensorCatalogueTests (fail)**
- [ ] **Step 2: Kör, FAIL**
- [ ] **Step 3: Uppdatera katalogen**
- [ ] **Step 4: Kör, PASS + build 0 varningar**
- [ ] **Step 5: Commit** `feat: fler Mode 01-PIDs i katalogen + Decode för special-PIDs`

### Task 3: LiveDataService (Communication)

**Files:**
- Create: `src/AudiAI.Communication/ObdII/LiveDataService.cs`
- Test: `tests/AudiAI.Tests/ObdII/LiveDataServiceTests.cs`

**Interfaces:**
- Consumes: `IOBDIIClient`, `ObdIIProtocol.DecodeSensorValue`, `SensorDefinition`, `LiveSensorReading`, `ReadResult<T>`, `DtcRecord`, `ObdIIProtocol.DecodeDtc`
- Produces:
  - `LiveDataService(IOBDIIClient client)`, `bool IsOpen => _client.IsOpen`, `Task AttachAsync(CancellationToken)` (attach-only)
  - `Task<IReadOnlyList<LiveSensorReading>> ReadSensorsAsync(IReadOnlyList<SensorDefinition> sensors, TimeSpan? timeout = null, CancellationToken ct = default)`
  - `Task<ReadResult<IReadOnlyList<byte>>> ReadSupportedPidsAsync(TimeSpan? timeout = null, CancellationToken ct = default)` (bitmap 0x00/0x20/0x40/0x60, stoppa vid första misslyckade blocket; första blocket negativt → Unsupported)
  - `Task<ReadResult<string>> ReadVinAsync(...)` (Mode 09 PID 0x02; hoppa över räknarbyte om data.Count==18 och data[0] litet; ASCII; trimma '\0')
  - `Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadConfirmedDtcsAsync(...)` (Mode 03) / `ReadPendingDtcsAsync(...)` (Mode 07) — 3-byte-grupper, `DecodeDtc`, statusbyte 0x18→Stored, 0x10→Pending, annars Unknown
  - `Task<ReadResult<IReadOnlyList<byte>>> ReadFreezeFrameAsync(byte pid, ...)` (Mode 02, flyttad från ObdIIService)
  - Privat: `SemaphoreSlim _gate(1,1)`, default timeout 2 s, `IsNegativeResponse` ("negative response" → Unsupported, annars Error), alla publika metoder genom gate; !IsOpen → AttachAsync → fortfarande stängd → Disconnected utan några sends.

- [ ] **Step 1: Skriv LiveDataServiceTests (fail)** — frånkopplad utan session → alla Disconnected + 0 sends; attach en gång; live-värden avkodas; mixed batch (en negativ → bara den Unsupported); timeout → Error; kast → Error; 5 parallella → MaxConcurrentSends == 1; bitmap 0x00/0x20/0x40 ok + 0x60 negativ → stoppa, samlade PIDs; första blocket negativt → Unsupported; VIN med och utan räknarbyte; DTC Mode 03/07; frysbild; avkodningsfel → Error.
- [ ] **Step 2: Kör, FAIL**
- [ ] **Step 3: Implementera LiveDataService** (mönster från BatteryVoltageService: gate, attach-only, klassificering).
- [ ] **Step 4: Kör testen, PASS + build 0 varningar**
- [ ] **Step 5: Commit** `feat: LiveDataService – serialiserad read-only OBD-II (PIDs, bitmap, VIN, DTC, frysbild)`

### Task 4: Simulatorn täcker hela katalogen

**Files:**
- Modify: `src/AudiAI.Communication/Bridge/SimulatedPassThru.cs` — `SimulateMode01Response`: lägg till 0x00 → FF FF FF FF, 0x03 → [0x02], 0x04 → [0x40], 0x08 → [0x80], 0x0B → [0x24], 0x0E → [0x80], 0x14 → [0x80,0x64] (två byte), 0x15 → [0x80,0x5A], 0x20 → bitmap [0x94,0x82,0x80,0x00], 0x21 → [0x00,0x64], 0x24 → [0x20,0x00], 0x26 → [0x1E], 0x29 → [0x80], 0x2F → [0x80], 0x31 → [0x03,0xE8], 0x40 → bitmap [0x16,0x80,0x10,0x00], 0x46 → [0x46], 0x51 → [0x01], 0x5C → [0x6E], 0x60 → [0x7F,0x01,0x31] (negativt).
- Create: `tests/AudiAI.Tests/ObdII/SimulatedEcuCatalogueTests.cs` — för varje katalog-sensor med ObdPid: skriv request via SimulatedPassThru, läs svar, `ObdIIProtocol.Decode` → mode/PID echoar; `DecodeSensorValue` kastar inte; värde inom [Minimum, Maximum] när satt.

- [ ] **Step 1: Skriv SimulatedEcuCatalogueTests (fail)**
- [ ] **Step 2: Kör, FAIL**
- [ ] **Step 3: Utöka SimulateMode01Response**
- [ ] **Step 4: Kör, PASS + build**
- [ ] **Step 5: Commit** `test: simulator svarar på hela sensorkatalogen`

### Task 5: Ta bort död ObdIIService

**Files:**
- Delete: `src/AudiAI.Vehicle/ObdII/ObdIIService.cs` (ingen referens i src/tester; metoderna lever i LiveDataService)

- [ ] **Step 1: `git rm` filen, bygg hela lösningen -c Release → 0 varningar, 0 fel**
- [ ] **Step 2: Commit** `chore: ta bort ObdIIService, konsoliderad i LiveDataService`

### Task 6: App – ReadingStatusToBrushConverter

**Files:**
- Create: `src/AudiAI.App/Converters/ReadingStatusToBrushConverter.cs` — samma form som BatteryVoltageStatusToBrushConverter men på `ReadingStatus`: Live→SuccessBrush, Unsupported→WarningBrush, Error→DangerBrush, annars TextSecondaryBrush.
- Modify: `src/AudiAI.App/App.xaml` — `<conv:ReadingStatusToBrushConverter x:Key="ReadingStatusBrush" />`
- Modify: `tests/AudiAI.Tests/ViewXamlTests.cs` — registrera `ReadingStatusBrush` i test-appens resurser.

- [ ] **Step 1: Skriv konverter + registrering, bygg, kör ViewXamlTests**
- [ ] **Step 2: Commit** `feat: ReadingStatusBrush-konverter`

### Task 7: LiveDataViewModel + bricka + tester

**Files:**
- Create: `src/AudiAI.App/ViewModels/LiveSensorTile.cs` — partial ObservableObject: `Sensor` (SensorDefinition), `DisplayName`, `Unit`, `Source`; observable `ValueText="–"`, `StatusText="Frånkopplad"`, `Status=ReadingStatus.Disconnected`; `Apply(LiveSensorReading r)`.
- Create: `src/AudiAI.App/ViewModels/LiveDataViewModel.cs` — ctor `(LiveDataService service, IReadOnlyList<SensorDefinition>? sensors = null)`; `_sensors` = katalogen filtrerad `ObdPid != null`; `ObservableCollection<LiveSensorTile> Tiles`; `DispatcherTimer` 2 s; skip-if-busy via `Interlocked.Exchange(ref _refreshing, 1)`; kommandon `StartPollingCommand`, `StopPollingCommand`, `ReadNowCommand`; `IsPolling`, `StatusText`; `Task RefreshStateAsync()` (en RefreshAsync); `Task RefreshAsync()` — anropar `service.ReadSensorsAsync(_sensors, 2 s)` och applicerar på brickor; `StopPolling()` publik. Formatering: Live → `FormatValue` (LookupByte-PIDs 0x03/0x1C/0x51 → svensk text via `DescribePidText`, annars `value.ToString("0.00", sv-SE)`); ValueText "N/A" vid Unsupported, "–" vid Disconnected/Error; StatusText Live/Stöds ej/Fel/Frånkopplad.
- Test: `tests/AudiAI.Tests/LiveDataViewModelTests.cs` — fake klient + service; RefreshAsync → brickor Live med rätt text (rpm "714,75"); frånkoppling → "–"/Frånkopplad (inga stale); negativ → "N/A"/Stöds ej; timeout → Fel; 0x03 → "Sluten slinga"; null-PID-sensor ej med i Tiles; Start/Stop sätter IsPolling; SessionClosesMidPolling rensar brickor.

- [ ] **Step 1: Skriv LiveDataViewModelTests (fail)**
- [ ] **Step 2: Kör, FAIL**
- [ ] **Step 3: Implementera LiveSensorTile + LiveDataViewModel**
- [ ] **Step 4: Kör, PASS + build 0 varningar**
- [ ] **Step 5: Commit** `feat: LiveDataViewModel med polling och sensorb brickor`

### Task 8: LiveDataView + XAML-koppling

**Files:**
- Create: `src/AudiAI.App/Views/LiveDataView.xaml` + `.xaml.cs` — headerkort "LIVEDATA" med knappar Starta polling / Stoppa polling / Läs nu + StatusText; ItemsControl (WrapPanel) över Tiles: per bricka ett Border-kort med DisplayName (Caption), ValueText (stort, färg via ReadingStatusBrush), rad med ellips + StatusText + Unit.
- Modify: `src/AudiAI.App/App.xaml` — DataTemplate LiveDataViewModel → LiveDataView.
- Modify: `tests/AudiAI.Tests/ViewXamlTests.cs` — lägg till `typeof(LiveDataView)` i vy-listan.

- [ ] **Step 1: Skriv vyn, koppla, kör ViewXamlTests (fail→pass) + build 0 varningar**
- [ ] **Step 2: Commit** `feat: Livedata-vy med live-brickor`

### Task 9: Navigation + fastexter

**Files:**
- Modify: `src/AudiAI.App/ViewModels/MainViewModel.cs` — ctor får `LiveDataViewModel liveData`; Pages lägger till `("livedata", "Livedata", "📈", liveData)` efter obdii; `OnSelectedPageChanged`: "livedata" → `_ = _liveData.RefreshStateAsync()`; vid byte bort från livedata → om IsPolling → StopPolling(); `PhaseLabel => "Fas 4 · skrivskyddad"`.
- Modify: `src/AudiAI.App/ViewModels/DashboardViewModel.cs` — flytta "Fas 4: OBD-II-läsning av VIN, felkoder och livedata" Pending→Implemented; lägg till "Livedata-sida: live-polling av Mode 01-PIDs var 2:a sekund"; `PhaseNotice` → "Fas 4: OBD-II read-only – VIN, felkoder och livedata via J2534/VAS."
- Modify: `tests/AudiAI.Tests/ViewModelTests.cs` + `tests/AudiAI.Tests/BatteryCornerGaugeTests.cs` — CreateMain får `new LiveDataViewModel(new LiveDataService(new FakeObdIIClient()))`.
- Modify: `DEVELOPMENT.md` — fas 4-raden: "(UI klar 2026-12-11; väntar verifiering mot riktig A3 8P)".

- [ ] **Step 1: Uppdatera MainViewModel + DashboardViewModel + tester, kör berörda tester + build**
- [ ] **Step 2: Commit** `feat: Livedata i navigationen, fas 4-märkning`

### Task 10: ObdIIViewModel via LiveDataService + VIN/DTC-knappar + DI

**Files:**
- Modify: `src/AudiAI.App/ViewModels/ObdIIViewModel.cs` — ctor `(LiveDataService service, string? outputDirectory = null)`; `CanSendObdII => _service.IsOpen`; `RefreshStateAsync` → `_service.AttachAsync()`; `ReadPidAsync` går via `_service.ReadSensorsAsync([sensor])` (Live → lägg till Measurement + text; Unsupported/Error/Disconnected → text); `ReadAllSupportedAsync` via `_service.ReadSupportedPidsAsync()`; nya kommandon `ReadVinCommand`, `ReadConfirmedDtcsCommand`, `ReadPendingDtcsCommand` + `ObservableCollection<DtcRecord> Dtcs`.
- Modify: `src/AudiAI.App/Views/ObdIIView.xaml` — knappar "Läs VIN", "Läs bekräftade DTC:er", "Läs väntande DTC:er" + enkel lista över Dtcs (Code + Status).
- Modify: `src/AudiAI.App/App.xaml.cs` — `services.AddSingleton<LiveDataService>()`; ObdIIViewModel-factory → `new ObdIIViewModel(sp.GetRequiredService<LiveDataService>())`; `services.AddSingleton(sp => new LiveDataViewModel(sp.GetRequiredService<LiveDataService>()))`.
- Modify: `tests/AudiAI.Tests/ObdII/ObdIIViewModelTests.cs` + `ObdIIE2ETests.cs` — wrappa fake-klienten i `new LiveDataService(fake)`; lägg till VIN/DTC-tester.

- [ ] **Step 1: Uppdatera VM + DI, kör ObdII-tester (fail→pass) + build 0 varningar**
- [ ] **Step 2: Uppdatera ObdIIView.xaml, kör ViewXamlTests**
- [ ] **Step 3: Commit** `feat: OBD-II-vyn läser VIN och DTC:er via LiveDataService`

### Task 11: Slutverifiering

- [ ] **Step 1:** Stoppa körande app; `dotnet build AudiAIDiagnostic.sln -c Release` → 0 varningar.
- [ ] **Step 2:** `dotnet test AudiAIDiagnostic.sln -c Release --nologo` → alla gröna.
- [ ] **Step 3:** Starta appen, kontrollera fönster + inga FTL i `%LOCALAPPDATA%\AudiAIDiagnostic\logs\` ; Livedata visar Frånkopplad utan session.
- [ ] **Step 4:** Simulator-smoke över bryggan (ping/open/connect/obdRequest 010C/0142/close) — bryggan är oförändrad men verifiera ändå.
- [ ] **Step 5:** Commit + rapportera: ändrade filer, hur livedata hämtas, J2534-återanvändning, testresultat, begränsningar (PID-stöd varierar per ECU; kabeln inte i bilen än → verifiering mot riktig A3 8P återstår som fas-4-gate).
