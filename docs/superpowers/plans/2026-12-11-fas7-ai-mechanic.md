# Fas 7 – AI-mekaniker (evidensbaserad): Implementationsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ersätt AI-mekaniker-placeholdern med en ärlig, read-only sida som hämtar en färsk diagnostiksnapshot och visar rangordnade hypoteser med bevis och nästa kontroll – offline som standard, med valfri LLM-formulering.

**Architecture:** En deterministisk regelmotor i `AudiAI.AI` äger hypoteser, styrka och bevis. `AudiAI.Communication` får en snapshot-tjänst som läser VIN/DTC/livedata via befintlig `LiveDataService` (samma serialiserings-gate). WPF-sidan visar resultatet; en valfri OpenAI-kompatibel klient (moln eller lokal Ollama) får bara formulera om regelmotorns hypoteser.

**Tech Stack:** .NET 10, WPF + CommunityToolkit.Mvvm, xUnit, System.Text.Json, HttpClient, sv-SE.

**Spec:** `docs/superpowers/specs/2026-12-11-fas7-ai-mechanic-design.md`

## Global Constraints

- Endast läsning: inga clearDTC-, write-, securityAccess-, routineControl- eller aktiveringsanrop. AI:n producerar text, aldrig kommandon.
- Ingen trafik utan öppen session; ingen auto-connect; en förfrågan i taget via `LiveDataService`.
- Inga påhittade värden eller felkoder: okänd DTC får en generisk, ärlig post; saknat livevärde ger "underlag saknas".
- `AudiAI.Core` inga projekt-/paketreferenser; `AudiAI.AI` refererar endast Core.
- API-nyckel läses endast från miljövariabel och får aldrig loggas, sparas eller skickas i prompten.
- VIN får aldrig ingå i en LLM-förfrågan.
- sv-SE i all UI-text; `TreatWarningsAsErrors=true` → Release 0 varningar.
- Varje task: test först (fail), implementera, test (pass), build 0 varningar, commit. Slut: hela sviten grön, appen startar utan FTL, push `master` + `main`.

## Review Focus

1. **Ingen öppen session:** analysknappen disabled och noll anrop. Test: `DiagnosticSnapshotServiceTests.Capture_WithoutOpenSession_ReturnsDisconnectedAndSendsNothing`, `AiMechanicViewModelTests.NoSession_CannotAnalyzeAndSendsNothing`.
2. **Saknat/ostött livevärde:** regeln får inte gissa eller stärkas. Test: `RuleBasedAiMechanicTests.Thermostat_WithoutCoolant_IsWeakAndReportsMissingEvidence`.
3. **Okänd felkod:** generisk post utan påhittad orsak. Test: `RuleBasedAiMechanicTests.UnknownCode_GetsGenericHonestHypothesis`.
4. **LLM-skräp:** påhittad DTC eller trasig JSON → regelmotorns svar. Test: `OpenAiCompatibleAiMechanicTests.Refine_RejectsInventedDtc`, `AiMechanicServiceTests.Analyze_RefinerFails_ReturnsBaseline`.
5. **Integritet:** VIN aldrig i LLM-body, nyckel aldrig i settings. Test: `OpenAiCompatibleAiMechanicTests.Refine_DoesNotSendVin`, `AiProviderSettingsTests.FromEnvironment_Reads...`.

---

### Task 1: Core-modeller för hypoteser och snapshot

**Files:**
- Create: `src/AudiAI.Core/Models/AiHypothesis.cs`
- Create: `src/AudiAI.Core/Models/DiagnosticSnapshot.cs`
- Create: `src/AudiAI.Core/Abstractions/IDiagnosticSnapshotService.cs`
- Modify: `src/AudiAI.Core/Abstractions/IAiMechanicService.cs`
- Test: `tests/AudiAI.Tests/AiMechanicModelTests.cs`

**Interfaces:**
- Produces:
```csharp
public enum AiHypothesisStrength { Strong, Possible, Weak }

public sealed record AiHypothesis
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public AiHypothesisStrength Strength { get; init; }
    public required string Reasoning { get; init; }
    public IReadOnlyList<string> Evidence { get; init; } = [];
    public IReadOnlyList<string> NextChecks { get; init; } = [];
    public IReadOnlyList<string> RelatedCodes { get; init; } = [];
    public string StrengthLabel { get; } // STARK / MÖJLIG / SVAG
}

public sealed record DiagnosticSnapshot(
    VehicleProfile Vehicle,
    string? Vin,
    IReadOnlyList<DtcRecord> Dtcs,
    IReadOnlyList<SensorReading> LiveData,
    DateTimeOffset CapturedUtc);

public sealed record SnapshotResult(
    ReadingStatus Status,
    DiagnosticSnapshot? Snapshot,
    string Message);

public interface IDiagnosticSnapshotService
{
    bool IsOpen { get; }
    Task AttachAsync(CancellationToken cancellationToken = default);
    Task<SnapshotResult> CaptureAsync(
        VehicleProfile vehicle,
        IReadOnlyList<SensorDefinition> sensors,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);
}
```
- `AiMechanicRequest` får `bool UseAiPhrasing { get; init; }` (default false).
- `AiMechanicResult` utökas sist med `IReadOnlyList<AiHypothesis>? Hypotheses = null`, `string Provider = "lokal regelmotor"`, `IReadOnlyList<string>? Observations = null` (bakåtkompatibelt).

- [ ] **Step 1:** Skriv `AiMechanicModelTests` med `Hypothesis_StrengthLabel_IsSwedish` (Strong → "STARK", `Evidence`/`RelatedCodes` tomma), `MechanicResult_DefaultsToLocalProvider` (`Provider == "lokal regelmotor"`, `Hypotheses == null`) och `MechanicRequest_AiPhrasingIsOffByDefault`.
- [ ] **Step 2:** Kör `dotnet test tests/AudiAI.Tests -c Release --filter "FullyQualifiedName~AiMechanicModelTests"` → FAIL (CS0246).
- [ ] **Step 3:** Implementera modellerna, interfacet och de additiva fälten.
- [ ] **Step 4:** Kör samma filter → PASS (3/3); `dotnet build AudiAIDiagnostic.sln -c Release` 0 varningar.
- [ ] **Step 5:** Commit `feat: Core-modeller for AI-hypoteser och diagnostiksnapshot`.

### Task 2: Regelkärna, kunskapsbas och misständningsregler

**Files:**
- Create: `src/AudiAI.AI/Rules/SensorKeys.cs` (public static: `Rpm`, `Coolant`, `IntakeAir`, `ShortTrim`, `LongTrim`, `Map`, `Maf`, `Load`, `O2Upstream`, `O2Downstream`, `Battery`, `Speed`)
- Create: `src/AudiAI.AI/Rules/RuleThresholds.cs` (`LeanTrimPercent=10.0`, `StrongLeanTrimPercent=15.0`, `LowBatteryVolts=11.8`, `ColdCoolantCelsius=70.0`, `HighIatCelsius=80.0`, `LowIatCelsius=-40.0`, `HighLoadPercent=40.0`)
- Create: `src/AudiAI.AI/Rules/SnapshotView.cs` (ordbok från `request.LiveData`, sista värdet per `Key` vinner; `double? Value(string key)`, `bool Has(string key)`; tal formateras sv-SE `"0.0"`)
- Create: `src/AudiAI.AI/Rules/DiagnosticKnowledgeBase.cs` (`string? Describe(string code)`; P0300–P0304 nu, resten i Task 3)
- Create: `src/AudiAI.AI/Rules/DiagnosticRuleEngine.cs` (intern; bygger hypoteser + observationer)
- Create: `src/AudiAI.AI/RuleBasedAiMechanic.cs` (`IAiMechanicService`)
- Test: `tests/AudiAI.Tests/RuleBasedAiMechanicTests.cs`

**Interfaces:**
- Produces: `RuleBasedAiMechanic.AnalyzeAsync` → `AiMechanicResult` med `Available = true`, `Provider = "lokal regelmotor"`, `Summary` = `"{n} hypotes(er) rangordnade efter bevis."` eller `"Inga felkoder rapporterade."`, `Detail = "Hypoteser – inte fastställd diagnos. Inga kommandon skickas till bilen."`
- Test-hjälpare i testfilen: `Request(IEnumerable<DtcRecord>, params SensorReading[])`, `Dtc(string)`, `Reading(string key, double value, string unit = "%")`.

**Regler i denna task:**

| Id | Matchar | Poäng | Styrka |
|---|---|---|---|
| `misfire.vacuum-leak` | P0300–P0304 | +1 LTFT ≥ 10; +1 STFT ≥ 10 | 2=Strong, 1=Possible, 0=Weak |
| `misfire.ignition` | P0300–P0304 | +2 om P0301–P0304; +1 om båda trims finns och abs < 10 | ≥2=Strong, 1=Possible, 0=Weak |
| `misfire.fuel-delivery` | P0300–P0304 | +1 LTFT ≥ 15; +1 load ≥ 40 | ≥2=Strong, 1=Possible, 0=Weak |

Filtrering: behåll poäng > 0; om ingen regel för koden fick poäng > 0, behåll den första som Weak. Sortera på `Strength` (Strong först), därefter `Id`.

- [ ] **Step 1:** Skriv testerna `Misfire_WithLeanTrim_PrefersVacuumLeak` (P0300 + LTFT 18 + STFT 12 → `misfire.vacuum-leak` Strong, `RelatedCodes` innehåller P0300, `Evidence` innehåller "18,0"), `Misfire_WithNormalTrim_KeepsIgnitionPossible` (LTFT 2 + STFT 1 → `misfire.ignition` Possible) och `Misfire_CylinderCode_StrengthensIgnition` (P0301 + normala trims → `misfire.ignition` Strong).
- [ ] **Step 2:** Kör `dotnet test ... --filter "FullyQualifiedName~RuleBasedAiMechanicTests"` → FAIL (CS0246).
- [ ] **Step 3:** Implementera `SnapshotView`, trösklar, kunskapsbas, regelmotor och `RuleBasedAiMechanic` enligt tabellen.
- [ ] **Step 4:** Kör samma filter → PASS (3/3); build 0 varningar.
- [ ] **Step 5:** Commit `feat: regelbaserad AI-mekaniker med misstandningshypoteser`.

### Task 3: Övriga regler, generisk fallback och observationer

**Files:**
- Modify: `src/AudiAI.AI/Rules/DiagnosticKnowledgeBase.cs` (P0171, P0174, P0420, P0430, P0128, P0112, P0113, P0440, P0442, P0455, P0507)
- Modify: `src/AudiAI.AI/Rules/DiagnosticRuleEngine.cs`
- Test: `tests/AudiAI.Tests/RuleBasedAiMechanicTests.cs`

**Nya regler:**

| Id | Matchar | Poäng | Styrka |
|---|---|---|---|
| `lean.vacuum-leak` | P0171/P0174 | +1 LTFT ≥ 10; +1 STFT ≥ 10 | 2=Strong, 1=Possible, 0=Weak |
| `lean.maf` | P0171/P0174 | +1 mager trim; +1 MAF finns | 2=Possible, 1=Weak |
| `lean.fuel-delivery` | P0171/P0174 | +1 LTFT ≥ 15; +1 load ≥ 40 | 2=Possible, 1=Weak |
| `catalyst.aging` | P0420/P0430 | +1 bas; +1 nedre lambdasond finns | 2=Strong, 1=Possible |
| `catalyst.exhaust-leak` | P0420/P0430 | 0 | Weak, endast om ingen annan > 0 |
| `coolant.thermostat` | P0128 | +2 kylvätska < 70; +1 kylvätska finns | 2=Strong, 1=Possible, 0=Weak |
| `coolant.sensor` | P0128 | 0 | Weak, endast om ingen annan > 0 |
| `iat.sensor-circuit` | P0112/P0113 | +1 IAT finns; +1 IAT utanför −40…80 | 2=Strong, 1=Possible, 0=Weak |
| `evap.gas-cap` | P0440/P0442/P0455 | +1 bas | Possible |
| `evap.purge-valve` | P0440/P0442/P0455 | 0 | Weak, endast om ingen annan > 0 |
| `evap.hose-leak` | P0440/P0442/P0455 | 0 | Weak, endast om ingen annan > 0 |
| `idle.vacuum-leak` | P0507 | +1 LTFT ≥ 10; +1 STFT ≥ 10 | 2=Strong, 1=Possible, 0=Weak |
| `idle.throttle-body` | P0507 | 0 | Weak, endast om ingen annan > 0 |

**Generisk fallback:** DTC utan familj → `generic.{code}`, Weak, rubrik `"{code} – {beskrivning}"` (eller `"okänd kod"`), evidens `"{code} ({status})"`, nästa kontroller "Läs frysta data för koden" / "Kontrollera koden mot fordonets verkstadslitteratur". Ingen påhittad orsak.

**Observationer (inte hypoteser):**
- Ingen livedata: `"Ingen livedata lästes; analysen bygger endast på felkoder."`
- Batteri < 11,8 V: `"Låg styrdonspänning: {v} V (under 11,8 V). Kontrollera batteri och laddning."`
- Kylvätska < 70 °C och RPM > 0: `"Kylvätskan är {t} °C – motorn är inte varm; låt den nå arbetstemperatur före nästa analys."`
- Trim med abs ≥ 10: `"Bränsletrimmet är {trim} % – blandningen är inte inom normalt område."`
- Saknat underlag: `"Underlag saknas: {sensorns visningsnamn}."`

- [ ] **Step 1:** Lägg till testerna `Lean_WithHighTrim_PrefersVacuumLeak` (P0171 + LTFT 20 + STFT 12 → `lean.vacuum-leak` Strong), `Catalyst_WithoutLiveData_OffersAgingAsPossible` (P0420 → enda hypotesen `catalyst.aging` Possible), `Thermostat_WithColdCoolant_IsStrong` (P0128 + 55 °C → Strong), `Thermostat_WithoutCoolant_IsWeakAndReportsMissingEvidence` (Weak + observation "Kylvätsketemperatur"), `UnknownCode_GetsGenericHonestHypothesis` (`generic.P1234`, Weak, endast P1234 i `RelatedCodes`), `Hypotheses_NeverReferenceCodesOutsideRequest` (P0171 → alla `RelatedCodes` = P0171), `NoDtcs_WithLowBattery_ReportsObservationNotHypothesis` (inga hypoteser, observation "11,5").
- [ ] **Step 2:** Kör filtret → FAIL på de nya testerna.
- [ ] **Step 3:** Implementera tabellen, fallback och observationer.
- [ ] **Step 4:** Kör filtret → PASS (10/10); build 0 varningar.
- [ ] **Step 5:** Commit `feat: regler for mager blandning, katalysator, termostat, EVAP och generiska koder`.

### Task 4: Snapshot-tjänst i kommunikationslagret

**Files:**
- Create: `src/AudiAI.Communication/ObdII/DiagnosticSnapshotService.cs`
- Test: `tests/AudiAI.Tests/DiagnosticSnapshotServiceTests.cs`

**Interfaces:**
- Consumes: `IDiagnosticSnapshotService`, `LiveDataService`, `ObdIIMode`, `ObdIIRequest`, `ObdIIResult`, `ObdIIResponse`.
- Produces: `DiagnosticSnapshotService(LiveDataService liveData) : IDiagnosticSnapshotService`.

**Beteende:**
1. `AttachAsync()` → `_liveData.AttachAsync()`.
2. `CaptureAsync`: om `!_liveData.IsOpen` → `SnapshotResult(Disconnected, null, "Ingen öppen session.")` utan anrop.
3. VIN via `ReadVinAsync` (Live → sträng, annars null).
4. Bekräftade DTC (Mode 03) och väntande DTC (Mode 07); `Disconnected` avbryter med `Disconnected`.
5. `ReadSensorsAsync(sensors, timeout, ct)`; endast `Status == Live && Value.HasValue` blir `SensorReading` med `RecordedUtc = reading.ReadAtUtc`.
6. `CapturedUtc = DateTimeOffset.UtcNow`; `Live` om minst en läsning lyckades, `Error` om sessionen är öppen men allt misslyckades.

- [ ] **Step 1:** Skriv `DiagnosticSnapshotServiceTests` med en lokal `SnapshotFakeClient` (samma mönster som `LiveDataViewModelTests.FakeObdClient`): `Capture_WithoutOpenSession_ReturnsDisconnectedAndSendsNothing` (IsOpen=false, OpenKeepsClosed=true → Disconnected, `Snapshot == null`, `SendCalls == 0`) och `Capture_ReadsVinDtcsAndOnlyLiveSensors` (svar för `09 02`, `03 00`, `07 00`, `01 0C`; `01 05` → `ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.")` → VIN, 2 DTC, endast RPM kvar med värdet 714,75).
- [ ] **Step 2:** Kör filtret → FAIL (CS0246).
- [ ] **Step 3:** Implementera tjänsten enligt beteendet.
- [ ] **Step 4:** Kör filtret → PASS (2/2); build 0 varningar.
- [ ] **Step 5:** Commit `feat: read-only diagnostiksnapshot for AI-analys`.

### Task 5: AI-mekaniker-sida, ViewModel och DI

**Files:**
- Create: `src/AudiAI.App/ViewModels/AiMechanicViewModel.cs`
- Create: `src/AudiAI.App/Views/AiMechanicView.xaml` + `.xaml.cs`
- Modify: `src/AudiAI.App/ViewModels/PlaceholderPageViewModel.cs` (ta bort gamla AI-klassen)
- Modify: `src/AudiAI.App/App.xaml` (DataTemplate → `AiMechanicView`)
- Modify: `src/AudiAI.App/App.xaml.cs` (DI)
- Modify: `src/AudiAI.App/ViewModels/MainViewModel.cs` (fält + hook `if (value?.Key == "ai") _ = _aiMechanic.RefreshStateAsync();`)
- Modify: `tests/AudiAI.Tests/Fakes.cs` (`FakeSnapshotService`, `FakeMechanicService`)
- Create: `tests/AudiAI.Tests/AiMechanicViewModelTests.cs`
- Modify: `ViewModelTests.cs`, `BatteryCornerGaugeTests.cs`, `ViewXamlTests.cs`

**Interfaces:**
```csharp
public sealed partial class AiMechanicViewModel : ObservableObject
{
    public AiMechanicViewModel(
        IDiagnosticSnapshotService snapshot,
        IAiMechanicService mechanic,
        VehicleProfile vehicle,
        AiProviderSettings? aiSettings = null,
        IReadOnlyList<SensorDefinition>? sensors = null);

    public ObservableCollection<DtcRecord> Dtcs { get; }
    public ObservableCollection<AiHypothesis> Hypotheses { get; }
    public ObservableCollection<string> Observations { get; }
    [ObservableProperty] private string statusText;
    [ObservableProperty] private string summaryText;
    [ObservableProperty] private string providerText;
    [ObservableProperty] private bool canAnalyze;
    [ObservableProperty] private bool isAnalyzing;
    [ObservableProperty] private bool useAiPhrasing;
    public bool AiAvailable => aiSettings?.IsConfigured == true;
    public Task RefreshStateAsync();
    [RelayCommand] public Task AnalyzeAsync();
}
```

**Beteende:**
- `RefreshStateAsync`: attach; `CanAnalyze = snapshot.IsOpen`; status "Redo – hämta data för analys." / "Frånkopplad – anslut via Gränssnitt.".
- `AnalyzeAsync`: guard `!CanAnalyze || IsAnalyzing`; sätt "Analyserar…"; `CaptureAsync(vehicle, sensors, TimeSpan.FromSeconds(2))`; om inte `Live` → status = `Message`; annars fyll DTC/hypoteser/observationer, bygg `AiMechanicRequest` (utan VIN) med `UseAiPhrasing`, anropa `mechanic.AnalyzeAsync`, sätt `SummaryText`/`ProviderText` och status `"Analys klar HH:mm:ss · {Provider}"`; `IsAnalyzing = false` i `finally`.
- `UseAiPhrasing` default false; kryssrutan disabled när `AiAvailable == false`.
- `sensors` default `ObdSensorCatalogue.Create().Where(s => s.ObdPid is not null)`.

- [ ] **Step 1:** Skriv `AiMechanicViewModelTests`: `NoSession_CannotAnalyzeAndSendsNothing` (CanAnalyze false, `CaptureCalls == 0`, `LastRequest == null`, status innehåller "Frånkopplad"), `Analyze_BuildsRequestFromSnapshot_AndShowsHypotheses` (snapshot med P0300 + RPM → request har båda, `Hypotheses` har 1, status "Analys klar"), `UseAiPhrasing_IsOffByDefault_AndPassedToRequest` (default false; sätt true → `LastRequest.UseAiPhrasing`). Lägg `FakeSnapshotService` (IsOpen, CaptureCalls, Result) och `FakeMechanicService` (LastRequest, Result) i `Fakes.cs`.
- [ ] **Step 2:** Kör filtret → FAIL (CS0246).
- [ ] **Step 3:** Implementera VM och vy; koppla DI (`IDiagnosticSnapshotService` → `DiagnosticSnapshotService`, `IAiMechanicService` → `RuleBasedAiMechanic`, VM-fabrik med `VehicleProfile`); uppdatera `App.xaml`, `MainViewModel` och de tre testfilerna.
- [ ] **Step 4:** Kör `--filter "FullyQualifiedName~AiMechanicViewModelTests|FullyQualifiedName~ViewXamlTests|FullyQualifiedName~ViewModelTests|FullyQualifiedName~BatteryCornerGaugeTests"` → PASS; build 0 varningar.
- [ ] **Step 5:** Commit `feat: AI-mekaniker-sida med snapshot, hypoteser och bevis`.

### Task 6: Providerinställningar, OpenAI-kompatibel klient och orkestrering

**Files:**
- Modify: `src/AudiAI.AI/AiProviderSettings.cs` (enum `None/OpenAiCompatible/Local`, `FromEnvironment(Func<string,string?>? read = null)`)
- Create: `src/AudiAI.AI/IAiMechanicRefiner.cs`
- Create: `src/AudiAI.AI/OpenAiCompatibleAiMechanic.cs`
- Create: `src/AudiAI.AI/AiMechanicService.cs`
- Modify: `src/AudiAI.App/App.xaml.cs` (DI)
- Modify: `src/AudiAI.App/ViewModels/SettingsViewModel.cs` (valfri `AiProviderSettings`, mappning `OpenAiCompatible` → "OpenAI-kompatibel")
- Modify: `tests/AudiAI.Tests/Fakes.cs` (`FakeRefiner`)
- Test: `AiProviderSettingsTests.cs`, `OpenAiCompatibleAiMechanicTests.cs`, `AiMechanicServiceTests.cs`

**Interfaces:**
```csharp
public enum AiProviderKind { None, OpenAiCompatible, Local }

public interface IAiMechanicRefiner
{
    bool IsConfigured { get; }
    Task<AiMechanicResult?> RefineAsync(
        AiMechanicRequest request,
        AiMechanicResult baseline,
        CancellationToken cancellationToken = default);
}

public sealed class OpenAiCompatibleAiMechanic : IAiMechanicRefiner
{
    public OpenAiCompatibleAiMechanic(
        HttpClient http,
        AiProviderSettings settings,
        Func<string, string?>? environment = null);
}

public sealed class AiMechanicService : IAiMechanicService
{
    public AiMechanicService(RuleBasedAiMechanic rules, IAiMechanicRefiner? refiner = null);
}
```

**Miljövariabler:** `AUDI_AI_PROVIDER` (`openai`/`openrouter`/`compatible`/`local`), `AUDI_AI_ENDPOINT`, `AUDI_AI_MODEL`, `AUDI_AI_API_KEY_ENV` (default `AUDI_AI_OPENROUTER_KEY`). `Local` default-endpoint `http://localhost:11434/v1/chat/completions`.

**LLM-kontrakt:** JSON `{ "summary": "...", "hypotheses": [{ "id": "...", "reasoning": "...", "nextChecks": ["..."] }] }`. `id` måste matcha baseline; okända id:n kastas. Alla DTC-koder i texten måste finnas i requesten, annars `null`. Styrka/evidens behålls från regelmotorn. `AiMechanicService` anropar refinern endast om `request.UseAiPhrasing && refiner.IsConfigured`; vid `null`/undantag returneras baseline med förklarande `Detail`. Prompten får aldrig innehålla `DiagnosticSnapshot.Vin` eller `VehicleProfile.Vin`.

- [ ] **Step 1:** Skriv `AiProviderSettingsTests` (`FromEnvironment` läser provider/endpoint/model/nyckelnamn; `Local` får localhost-default och `IsConfigured` utan nyckel) och `OpenAiCompatibleAiMechanicTests` med `StubHandler`/`ResponseWith`/`RequestWithP0300`: `Refine_MergesReasoning_FromKnownHypothesis` (ny summary/reasoning, Strong behålls, Provider "AI-formulering"), `Refine_RejectsInventedDtc` (P1234 i text → `null`), `Refine_DoesNotSendVin` (body innehåller inte "WAUZZZ"). Skriv `AiMechanicServiceTests`: `Analyze_WithoutAiPhrasing_ReturnsRuleResult` (refiner aldrig anropad), `Analyze_WithAiPhrasing_UsesRefiner`, `Analyze_RefinerFails_ReturnsBaseline`.
- [ ] **Step 2:** Kör filtret → FAIL (kompileringsfel).
- [ ] **Step 3:** Implementera settings/refiner/orkestrering; bygg prompt utan VIN; `Authorization: Bearer` endast om nyckel finns; parsa `choices[0].message.content`, ta bort ```-staket, validera.
- [ ] **Step 4:** Koppla DI (`AiProviderSettings.FromEnvironment()`, `IAiMechanicRefiner` → `OpenAiCompatibleAiMechanic`, `IAiMechanicService` → `AiMechanicService`), skicka settings till `AiMechanicViewModel` och `SettingsViewModel`; kör filtret → PASS; build 0 varningar.
- [ ] **Step 5:** Commit `feat: valfri OpenAI-kompatibel AI-formulering (moln eller lokal)`.

### Task 7: Dokumentation, faslabel och slutverifiering

**Files:**
- Modify: `DEVELOPMENT.md`, `README.md`
- Modify: `src/AudiAI.App/ViewModels/MainViewModel.cs` (`PhaseLabel` → `"Fas 7 · skrivskyddad"`)
- Modify: `src/AudiAI.App/ViewModels/DashboardViewModel.cs` (AI-mekaniker till `Implemented`, bort från `Pending`, uppdatera `PhaseNotice`)
- Modify: `src/AudiAI.App/ViewModels/SettingsViewModel.cs` (`VersionLabel` → `"Version {VersionText} (fas 7)"`)

- [ ] **Step 1:** Uppdatera docs/labels: regelmotorn offline, LLM valfri, VIN skickas aldrig, on-car-gaten kvarstår; README-status/tabell + testantal efter körningen.
- [ ] **Step 2:** `dotnet build AudiAIDiagnostic.sln -c Release --nologo` → `0 Warning(s)`, `0 Error(s)`.
- [ ] **Step 3:** `dotnet test AudiAIDiagnostic.sln -c Release --nologo` → 0 failed.
- [ ] **Step 4:** Starta appen 5–8 s, stäng; kontrollera senaste loggen under `%LOCALAPPDATA%\AudiAIDiagnostic\logs` → ingen `FTL`/`Fatal`.
- [ ] **Step 5:** Commit `docs: fas 7 AI-mekaniker i roadmap och README`; `git push origin master`; `git push origin master:main`.

---

## Self-Review

- **Spec-täckning:** Task 1–3 = regler/kunskapsbas/ärlighet; Task 4 = snapshot; Task 5 = UI/DI; Task 6 = provider-neutral LLM + lokal AI; Task 7 = docs/verifiering. Alla spec-avsnitt har en task.
- **Review Focus:** varje rad har ett test i den task som äger koden.
- **Typkonsistens:** `AiHypothesis`, `DiagnosticSnapshot`, `SnapshotResult`, `IDiagnosticSnapshotService`, `AiMechanicResult`, `AiMechanicRequest.UseAiPhrasing`, `IAiMechanicRefiner` används med samma namn i alla tasks.
- **Proportion:** planen anger signaturer, regelpoäng och testnamn; implementationens kroppar lämnas till utföraren.
