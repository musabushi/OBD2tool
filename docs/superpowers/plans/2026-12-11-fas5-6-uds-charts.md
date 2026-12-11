# Fas 5 + Fas 6 – read-only UDS och live-grafer: Implementationsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fas 6: live-graf på Livedata-sidan med historik per sensor. Fas 5: read-only UDS (0x22 RDBI, 0x19 0x02) över befintlig J2534/ISO-TP-kedja via additivt bryggprotokoll v3, med riktig Diagnostik-sida — allt simulerat och testat utan bil, on-car-gaten kvar.

**Architecture:** Bryggprotokoll v3 lägger till `udsRequest` (samma WriteMsgs/ReadMsgs, konfigurerbart CAN-id, svarsbas canId+8). `UdsService` serialiserar alla UDS-läsningar genom en gate och klassificerar som fas 4 (Live/Stöds ej/Fel/Frånkopplad). Graferna är ren UI ovanpå `LiveDataViewModel`s befintliga polling med ringbuffert per bricka (LiveCharts2 finns redan refererad).

**Tech Stack:** .NET 10, WPF + CommunityToolkit.Mvvm, LiveChartsCore.SkiaSharpView.WPF 2.2.0, xUnit, ISO 15765-2 / ISO 14229 över J2534-brygga, sv-SE.

**Spec:** `docs/superpowers/specs/2026-12-11-fas5-6-design.md` (godkänd 2026-12-11)

## Global Constraints

- Endast läsning. UDS: **aldrig** 0x10 (session control), 0x14 (clearDTC), 0x27 (SecurityAccess), 0x2E (WriteDataByIdentifier), 0x31 (RoutineControl). Inga Mode 04, ingen programmering/kodning/aktivering.
- Bryggprotokoll v3 är additivt: gamla metoder (ping/open/close/connect/disconnect/obdRequest/batteryVoltage) fungerar oförändrat; hosten ompubliceras samtidigt som appen.
- All UDS-trafik via `IDiagnosticSessionManager` → J2534-session; VAS 6154 svarar explicit "stöds ej ännu" (ingen tyst fallback, aldrig blandade transporter).
- Alla förfrågningar serialiserade via `SemaphoreSlim(1,1)`; ingen trafik utan öppen session (Disconnected utan sends).
- Grafer: historik bara från `ReadingStatus.Live`, ringbuffer max 120 punkter (4 min vid 2 s); inga påhittade/extrapolerade punkter.
- `AudiAI.Core` inga projekt-/paketreferenser. `TreatWarningsAsErrors=true` → Release 0 varningar.
- Svenska UI-strängar, sv-SE-formatering. En session i taget, ingen auto-connect.
- Varje task: test först (fail), implementera, test (pass), bygg 0 varningar, commit. Slut: hela sviten grön, appen startar utan FTL, push `master` + `main`.

## Review Focus

1. **Skriv-tjänster får aldrig gå genom UDS-lagret** – bara 0x22/0x19 0x02 kodas; övriga services avvisas lokalt. Test: `UdsServiceTests.WriteService_IsRefusedLocally` + `SimulatedEcuUdsTests.UnknownService_GetsNegativeResponse`.
2. **Ingen trafik utan öppen session** – UDS utan session → Disconnected, 0 sends. Test: `UdsServiceTests.NoSession_ReturnsDisconnected_WithoutTraffic`.
3. **Serialisering** – parallella UDS-läsningar ger max 1 samtidig send. Test: `UdsServiceTests.NeverRunsParallel`.
4. **Negativt UDS-svar (7F 22 31)** → "Stöds ej" med NRC, inte Error. Test: `UdsServiceTests.NegativeResponse_ReturnsUnsupported_WithNrc`.
5. **Graf-historik är ärlig** – inga punkter vid Fel/Stöds ej/Frånkopplad, cap 120, väljarbyte bygger om serien. Test: `LiveDataViewModelTests.History_*`.

---

### Task 1: Core – bryggprotokoll v3

**Files:**
- Modify: `src/AudiAI.Core/Bridge/BridgeProtocol.cs` — `Version = 3`; `BridgeMethods.UdsRequest = "udsRequest"`; uppdatera XML-doc (read-only UDS-läsning, inga skrivningar)
- Modify: `src/AudiAI.Core/Bridge/BridgeMessages.cs` — `public sealed record UdsRequestParams(int ChannelId, string Data, int? CanId = null, int? TimeoutMs = null);` och `public sealed record UdsRequestResult(string Data);`
- Modify: `src/AudiAI.Communication/Bridge/BridgeServer.cs` — unknown-method-texten uppdateras till att nämna read-only-metoderna (ingen testning på exakt text)
- Test: `tests/AudiAI.Tests/BridgeServerTests.cs` — ny `UdsRequest_IsKnownMethod` (kräver Task 3 för fullständigt svar; i Task 1 testas att metoden inte ger `UnknownMethod`), `ProtocolVersion_IsThree`

**Interfaces:**
- Produces: `BridgeProtocol.Version == 3`, `BridgeMethods.UdsRequest`, `UdsRequestParams(int ChannelId, string Data, int? CanId = null, int? TimeoutMs = null)`, `UdsRequestResult(string Data)`

- [ ] **Step 1:** Lägg till test att `BridgeProtocol.Version == 3` och att `udsRequest` inte svarar `UnknownMethod` (den kan svara InvalidRequest tills Task 3).
- [ ] **Step 2:** Kör `dotnet test ... --filter "FullyQualifiedName~BridgeServerTests"` → FAIL.
- [ ] **Step 3:** Implementera Version=3, metoden, records; uppdatera doc-text.
- [ ] **Step 4:** Kör testen → PASS; `dotnet build AudiAIDiagnostic.sln -c Release` 0 varningar.
- [ ] **Step 5:** Commit `feat: bryggprotokoll v3 – udsRequest (additiv, read-only)`.

### Task 2: ISO-TP med konfigurerbart CAN-id

**Files:**
- Modify: `src/AudiAI.Communication/J2534/IsoTpFraming.cs` — `BuildRequest(ReadOnlySpan<byte> payload, int canId = ObdRequestId)`; `IsResponseId(int canId, int expectedResponseId)`; `IsObdResponseId` delegerar till intervall 0x7E8–0x7EF
- Modify: `src/AudiAI.Core/Bridge/IPassThruApi.cs` — nya medlemmar med default-implementation:
  - `int WriteMsgs(int channelId, byte[] data, int canId) => WriteMsgs(channelId, data);`
  - `int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout, int expectedResponseCanId) { var n = ReadMsgs(channelId, buffer, out numMsgs, timeout); return n; }`
- Modify: `src/AudiAI.Communication/J2534/J2534NativeApi.cs` — overrida båda overloads; `WriteMsgs(ch, data, canId)` använder `IsoTpFraming.BuildRequest(data, canId)`; `ReadMsgs(..., expectedResponseCanId)` filtrerar `IsoTpFraming.IsResponseId(frame.CanId, expectedResponseCanId)`
- Modify: `src/AudiAI.Communication/J2534/NativePassThruApi.cs` — delegera overloads
- Modify: `src/AudiAI.Communication/Bridge/SimulatedPassThru.cs` — `WriteMsgs(ch, data, canId)` sparar canId; `ReadMsgs(..., expectedResponseCanId)` svarar bara om canId matchar (annars 0 = timeout)
- Test: `tests/AudiAI.Tests/J2534/IsoTpFramingTests.cs` (befintlig fil) — `BuildRequest_UsesSuppliedCanId` (0x7E0 → bytes 00 00 07 E0; 0x7E1 → 00 00 07 E1), `IsResponseId_MatchesExpectedBase`

**Interfaces:**
- Produces: `IsoTpFraming.BuildRequest(payload, canId)`, `IsoTpFraming.IsResponseId(canId, expectedResponseId)`, `IPassThruApi.WriteMsgs(ch, data, canId)`, `IPassThruApi.ReadMsgs(ch, buf, out n, timeout, expectedResponseCanId)`

- [ ] **Step 1:** Skriv IsoTpFraming-testerna (fail).
- [ ] **Step 2:** Kör → FAIL.
- [ ] **Step 3:** Implementera overloads i IsoTpFraming, IPassThruApi, J2534NativeApi, NativePassThruApi, SimulatedPassThru.
- [ ] **Step 4:** Kör IsoTpFramingTests + BridgeServerTests + BridgeClientTests → PASS; build 0 varningar.
- [ ] **Step 5:** Commit `feat: ISO-TP med valbart CAN-id (0x7E0/0x7E1) för UDS`.

### Task 3: BridgeServer.HandleUdsRequest + BridgeClient.SendUdsRequestAsync

**Files:**
- Modify: `src/AudiAI.Communication/Bridge/BridgeServer.cs` — `BridgeMethods.UdsRequest => HandleUdsRequest(request)`; handler: kräver `data` (hex), `canId` default `IsoTpFraming.ObdRequestId` (0x7E0), `timeoutMs` default 1000; `WriteMsgs(ch, bytes, canId)`; `ReadMsgs(ch, buf, out n, timeoutMs, canId + 8)`; returnerar hex
- Modify: `src/AudiAI.Communication/Bridge/BridgeClient.cs` — `public Task<UdsRequestResult> SendUdsRequestAsync(int channelId, byte[] payload, int? canId = null, int timeoutMs = 1000, CancellationToken ct = default)` → `Deserialize<UdsRequestResult>(await SendAsync(BridgeMethods.UdsRequest, new UdsRequestParams(...)))`
- Test: `tests/AudiAI.Tests/BridgeServerTests.cs` — `UdsRequest_ReadsVinFromSimulator` (payload `22F190` → `62F190…`), `UdsRequest_InvalidHex_IsRejected`, `UdsRequest_MissingData_IsRejected`
- Test: `tests/AudiAI.Tests/BridgeClientTests.cs` — `UdsRequest_RoundTrips` mot in-memory pipe (server + SimulatedPassThru)

**Interfaces:**
- Consumes: Task 1-records, Task 2-overloads
- Produces: `BridgeServer` `udsRequest`-hantering; `BridgeClient.SendUdsRequestAsync(int channelId, byte[] payload, int? canId = null, int timeoutMs = 1000, CancellationToken ct = default) → Task<UdsRequestResult>`

- [ ] **Step 1:** Skriv server- och klienttesterna (fail; Task 4 gör simulator-svaret, så VIN-testet kan kräva Task 4 – lägg VIN-asserten i Task 4 och här bara transport/hex).
- [ ] **Step 2:** Kör → FAIL.
- [ ] **Step 3:** Implementera handler + klientmetod.
- [ ] **Step 4:** Kör BridgeServerTests + BridgeClientTests → PASS; build 0 varningar.
- [ ] **Step 5:** Commit `feat: udsRequest i bryggserver och -klient (v3)`.

### Task 4: Simulatorn svarar på UDS

**Files:**
- Modify: `src/AudiAI.Communication/Bridge/SimulatedPassThru.cs` — UDS-svar (bare payload, ingen ISO-TP-framing):
  - `22 F1 90` → `62 F1 90` + ASCII `WAUZZZ8P37A123456`
  - `19 02 <mask>` → `59 02 FF 03 00 18` (P0300, stored) + ev. `03 00 10` (pending)
  - annan DID (`22 xx yy`) → `7F 22 31` (requestOutOfRange)
  - annan service (0x10/0x14/0x27/0x2E/0x31 …) → `7F <svc> 11` (serviceNotSupported)
  - canId utanför `{0x7E0, 0x7E1}` → ReadMsgs returnerar 0
- Test: `tests/AudiAI.Tests/ObdII/SimulatedEcuUdsTests.cs` — VIN via simulerad UDS, DTC, okänt DID negativt, skrivservice negativt, okänd canId → 0 byte; `BridgeServerTests.UdsRequest_ReadsVinFromSimulator`

**Interfaces:**
- Consumes: Task 2-overloads, Task 3-handler
- Produces: simulerade UDS-svar för alla UDS-tester/smoke

- [ ] **Step 1:** Skriv SimulatedEcuUdsTests (fail).
- [ ] **Step 2:** Kör → FAIL.
- [ ] **Step 3:** Implementera UDS-svar i SimulatedPassThru.
- [ ] **Step 4:** Kör SimulatedEcuUdsTests + BridgeServerTests + BridgeClientTests + befintliga simulator-tester → PASS; build.
- [ ] **Step 5:** Commit `test: simulatorn svarar på read-only UDS (VIN, DTC, negativa svar)`.

### Task 5: UDS-modeller, protokoll, sessionsplumbing och UdsService

**Files:**
- Create: `src/AudiAI.Core/Models/UdsResult.cs` — `public sealed record UdsResult(bool Success, IReadOnlyList<byte> Data, string Message)` + `Ok(byte[])`, `Failed(string)`
- Create: `src/AudiAI.Core/Uds/UdsProtocol.cs` — `EncodeReadDataByIdentifier(ushort did) → [0x22, hi, lo]`; `EncodeReadDtcByStatusMask(byte mask) → [0x19, 0x02, mask]`; `TryParseNegative(byte[] payload, out byte service, out byte nrc)`; `NrcText(byte nrc)` (t.ex. 0x11 "serviceNotSupported", 0x12 "subFunctionNotSupported", 0x22 "conditionsNotCorrect", 0x31 "requestOutOfRange", annars "NRC 0xXX")
- Modify: `src/AudiAI.Core/Abstractions/IDiagnosticSession.cs` — `Task<UdsResult> SendUdsRequestAsync(int canId, byte[] payload, TimeSpan? timeout = null, CancellationToken ct = default);`
- Modify: `src/AudiAI.Core/Abstractions/`/`IDiagnosticSessionManager.cs` — samma metod med `string interfaceId`
- Modify: `src/AudiAI.Communication/Sessions/J2534DiagnosticSession.cs` — via `_client.SendUdsRequestAsync(_channelId, payload, canId, timeoutMs)`; `BridgeException` med `Timeout` → `UdsResult.Failed("Ingen svar från ECU inom tidsgränsen.")`, annars felmeddelande
- Modify: `src/AudiAI.Communication/Sessions/Vas6154DiagnosticSession.cs` — returnerar `UdsResult.Failed("UDS över VAS 6154 stöds ännu inte – använd J2534-kabeln.")`
- Modify: `src/AudiAI.Communication/Sessions/DiagnosticSessionManager.cs` — delegerar (okänd session → Failed)
- Create: `src/AudiAI.Communication/Uds/UdsService.cs` — ctor `(IDiagnosticSessionManager sessions)`; `bool IsOpen`; `Task AttachAsync(CancellationToken)` (hittar öppen session som `SessionObdIIClient.OpenAsync`); `SemaphoreSlim(1,1)` gate; `Task<ReadResult<string>> ReadVinUdsAsync(int canId = 0x7E0, TimeSpan? timeout = null, CancellationToken ct = default)` (0xF190, ASCII, trim); `Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadDtcsUdsAsync(byte mask = 0xFF, int canId = 0x7E0, ...)` (0x19 0x02; svaret `59 02 mask` + 3-byte-grupper → `DtcRecord` med statusbyte 0x18→Stored, 0x10→Pending, annars Unknown)
- Test: `tests/AudiAI.Tests/Uds/UdsServiceTests.cs` — fake `IDiagnosticSessionManager`: ingen session → Disconnected + 0 sends; 0x62-svar → VIN; 0x7F 22 31 → Unsupported med "requestOutOfRange"; timeout → Error; skrivservice (0x14/0x2E) → lokalt avvisad utan send; 5 parallella → max 1 samtidig; VAS-svar → "stöds ej ännu"

**Interfaces:**
- Consumes: Task 1–4
- Produces: `UdsResult`, `UdsProtocol`, `IDiagnosticSession.SendUdsRequestAsync`, `IDiagnosticSessionManager.SendUdsRequestAsync`, `UdsService.ReadVinUdsAsync`, `UdsService.ReadDtcsUdsAsync`, `UdsService.AttachAsync`, `UdsService.IsOpen`

- [ ] **Step 1:** Skriv UdsServiceTests + UdsProtocol-tester (fail).
- [ ] **Step 2:** Kör → FAIL.
- [ ] **Step 3:** Implementera modeller, protokoll, sessionsmetoder, UdsService.
- [ ] **Step 4:** Kör UdsService-testerna + alla sessions-/bridge-tester → PASS; build 0 varningar.
- [ ] **Step 5:** Commit `feat: read-only UDS (0x22/0x19 0x02) med serialiserad UdsService och sessionsstöd`.

### Task 6: Vehicle – UDS-katalog

**Files:**
- Create: `src/AudiAI.Vehicle/UdsCatalogue.cs` — `public static class UdsCatalogue`:
  - `IReadOnlyList<UdsEcuAddress> Ecus` (records i Core.Models): 0x7E0 "Motor", 0x7E1 "Växellåda", 0x7E2 "Bromsar/ABS", alla `Note = "Vanlig VAG-adress – verifieras mot bilen"`; 0x7E0 `Verified = false`
  - `IReadOnlyList<UdsDid> Dids`: 0xF190 `key "vehicle.vin"`, namn "VIN (UDS)"
- Create: `src/AudiAI.Core/Models/UdsCatalogueModels.cs` — `UdsEcuAddress(int CanId, string Name, string Note)`; `UdsDid(ushort Did, string Key, string Name)`
- Test: `tests/AudiAI.Tests/Vehicle/UdsCatalogueTests.cs` — canIds 0x7E0–0x7E7, unika, F190 finns, alla notes icke-tomma

- [ ] **Step 1:** Skriv UdsCatalogueTests (fail).
- [ ] **Step 2:** Kör → FAIL.
- [ ] **Step 3:** Implementera records + katalog.
- [ ] **Step 4:** Kör → PASS; build.
- [ ] **Step 5:** Commit `feat: UDS-katalog (VIN F190 + vanliga VAG-ECU-adresser, overifierade)`.

### Task 7: Diagnostik-sidan (VM + vy)

**Files:**
- Modify: `src/AudiAI.App/ViewModels/PlaceholderPageViewModel.cs` — ta bort `DiagnosticsViewModel` (ersätts)
- Create: `src/AudiAI.App/ViewModels/DiagnosticsViewModel.cs` — ctor `(UdsService service, IReadOnlyList<UdsEcuAddress>? ecus = null)`; `Ecus`, `SelectedEcu` (första), `CanRead => _service.IsOpen`, `[ObservableProperty] string vinText = "–"`, `[ObservableProperty] string statusText = "Frånkopplad – anslut via Gränssnitt."`, `ObservableCollection<DtcRecord> Dtcs`; `RefreshStateAsync()` (AttachAsync + OnPropertyChanged(CanRead)); `[RelayCommand] ReadUdsVinAsync` (0x7E0-adress från SelectedEcu; Live → `vinText = result.Value`; Unsupported → "Stöds ej (NRC …)"; Disconnected → uppmaning), `[RelayCommand] ReadUdsDtcsAsync` (fyller Dtcs; "X st" eller fel)
- Create: `src/AudiAI.App/Views/DiagnosticsView.xaml(.cs)` — ECU-ComboBox, två knappar (IsEnabled=CanRead), VIN-text, DTC-lista, statusrad; svenska strängar
- Modify: `src/AudiAI.App/App.xaml` — DataTemplate `DiagnosticsViewModel` → `DiagnosticsView`
- Modify: `src/AudiAI.App/App.xaml.cs` — `AddSingleton<UdsService>()`, `DiagnosticsViewModel` factory
- Modify: `src/AudiAI.App/ViewModels/MainViewModel.cs` — på `OnSelectedPageChanged` key `"diagnostics"` → `_ = diagnostics.RefreshStateAsync()` (behöver fältet)
- Test: `tests/AudiAI.Tests/DiagnosticsViewModelTests.cs` — låst utan session; VIN visas; DTC-lista; negativt svar → "Stöds ej"; frånkopplad → uppmaning
- Test: `tests/AudiAI.Tests/ViewXamlTests.cs` — `typeof(DiagnosticsView)`; `tests/AudiAI.Tests/ViewModelTests.cs` — CreateMain med ny ctor

**Interfaces:**
- Consumes: Task 5 (`UdsService`), Task 6 (katalog)
- Produces: `DiagnosticsViewModel`, `DiagnosticsView`; MainViewModel diagnostics-refresh

- [ ] **Step 1:** Skriv DiagnosticsViewModelTests (fail) + uppdatera CreateMain/ViewXamlTests.
- [ ] **Step 2:** Kör → FAIL.
- [ ] **Step 3:** Implementera VM, vy, DataTemplate, DI, MainViewModel-hook.
- [ ] **Step 4:** Kör DiagnosticsViewModelTests + ViewXamlTests + ViewModelTests → PASS; build 0 varningar.
- [ ] **Step 5:** Commit `feat: Diagnostik-sida med read-only UDS (VIN, DTC) – ersätter placeholder`.

### Task 8: Fas 6 – live-graf på Livedata-sidan

**Files:**
- Modify: `src/AudiAI.App/ViewModels/LiveSensorTile.cs` — `public const int MaxHistoryPoints = 120;` `public Queue<(DateTimeOffset Utc, double Value)> History { get; } = new();` `public void AppendHistory(DateTimeOffset utc, double value)` (cap)
- Modify: `src/AudiAI.App/ViewModels/LiveDataViewModel.cs` — `[ObservableProperty] LiveSensorTile? selectedTile` (init första); `ObservableCollection<ISeries> ChartSeries { get; }`; `Axis[] ChartXAxes { get; }` (LiveCharts2, tidsetikett `HH:mm:ss`); `partial void OnSelectedTileChanged(...)` → `RebuildChart()`; i `RefreshAsync`: vid Live `tile.AppendHistory(...)` + om tile == SelectedTile `RebuildChart()`; `RebuildChart()` bygger `LineSeries<ObservablePoint>` med X = sekunder sedan första punkten
- Modify: `src/AudiAI.App/Views/LiveDataView.xaml` — `xmlns:lvc`, ComboBox (`ItemsSource=Tiles`, `DisplayMemberPath=DisplayName`, `SelectedItem=SelectedTile`), `lvc:CartesianChart` under brickorna (höjd 260)
- Test: `tests/AudiAI.Tests/LiveDataViewModelTests.cs` — `History_OnlyLiveValuesAreAppended`, `History_IsCappedAt120`, `History_NoAppendOnUnsupportedOrError`, `SelectingTile_RebuildsChartFromItsHistory`

**Interfaces:**
- Consumes: fas-4 `LiveDataViewModel`/`LiveSensorTile`
- Produces: historik + chart-serier; `LiveSensorTile.History`, `MaxHistoryPoints`, `AppendHistory`

- [ ] **Step 1:** Skriv historik-/chart-testerna (fail).
- [ ] **Step 2:** Kör → FAIL.
- [ ] **Step 3:** Implementera tile-historik, VM-serier, XAML-chart.
- [ ] **Step 4:** Kör LiveDataViewModelTests + ViewXamlTests → PASS; build 0 varningar.
- [ ] **Step 5:** Commit `feat: live-graf på Livedata-sidan (ringbuffert per sensor, LiveCharts2)`.

### Task 9: DI, docs och fasmarkering

**Files:**
- Modify: `src/AudiAI.App/App.xaml.cs` — verifiera wiring (UdsService, DiagnosticsViewModel) efter Task 7
- Modify: `src/AudiAI.App/ViewModels/DashboardViewModel.cs` — flytta fas 5/6-poster: Implemented += "UDS read-only (VIN 0xF190, DTC 0x19 0x02) via J2534", "Live-graf på Livedata-sidan"; Pending tar bort fas 5/6, behåller on-car-verifiering
- Modify: `src/AudiAI.App/ViewModels/MainViewModel.cs` — `PhaseLabel => "Fas 5–6 · skrivskyddad"`
- Modify: `DEVELOPMENT.md` — roadmap-rad 5 och 6 (UI klar 2026-12-11, väntar on-car/UDS-verifiering), bridge protocol-sektion: v3 + udsRequest, known constraints
- Test: `tests/AudiAI.Tests/ViewModelTests.cs` — fastext om det testas

- [ ] **Step 1:** Uppdatera ev. tester på fastext (fail om de finns).
- [ ] **Step 2:** Kör → FAIL/PASS enligt vad som ändras.
- [ ] **Step 3:** Uppdatera docs + texter.
- [ ] **Step 4:** Kör ViewModelTests → PASS; build 0 varningar.
- [ ] **Step 5:** Commit `docs: fas 5/6 i roadmap, bryggprotokoll v3 dokumenterat`.

### Task 10: Host v3, smoke och slutverifiering

**Files:**
- Publicera om: `dotnet publish src/AudiAI.J2534Host -c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o %LOCALAPPDATA%\AudiAIDiagnostic\j2534host`
- Smoke-script: `%TEMP%\opencode\bridge-uds-smoke.ps1` (ping → open → connect → udsRequest 22F190 canId 2016 → obdRequest 010C → disconnect → close)
- Modify vid behov: `DEVELOPMENT.md` verifieringstabell

- [ ] **Step 1:** Stoppa appen, fullt Release-bygge (0 varningar), hela `dotnet test AudiAIDiagnostic.sln -c Release`.
- [ ] **Step 2:** Publicera host, kör `--selftest` (X86) och UDS-smoke mot simulatorn.
- [ ] **Step 3:** Starta appen, kontrollera fönster + logg utan FTL.
- [ ] **Step 4:** Commit ev. kvarvarande ändringar; `git push origin master` + `git push origin master:main`.
- [ ] **Step 5:** Rapportera till användaren på svenska: ändrade filer, hur UDS/grafer fungerar, J2534-återanvändning, testresultat, kvarvarande on-car-gate.
