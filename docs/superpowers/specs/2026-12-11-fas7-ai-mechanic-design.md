# Design: Fas 7 – AI-mekaniker (evidensbaserad, två steg)

**Datum:** 2026-12-11  
**Projekt:** AUDI AI DIAGNOSTIC (fas 7 enligt roadmap i DEVELOPMENT.md)  
**Status:** Förslag – väntar på användarens godkännande  
**Valt tillvägagångssätt:** Alternativ C (hybrid), byggt i två steg: först en deterministisk regelmotor som fungerar helt offline, därefter en valfri LLM-formulering ovanpå. Anledning: användbar och testbar utan API-nyckel, ingen risk för påhittade felkoder, och AI kan läggas till utan att kärnan ändras.

---

## 1. Intent och varför

Fas 4–6 gav read-only OBD-II (VIN, DTC, livedata), read-only UDS och live-grafer. Allt är verifierat mot simulatorn men ännu inte mot bilen. Nästa steg enligt roadmapen är **AI-mekaniker med rangordnade hypoteser och svenska förklaringar**, med gaten "AI cannot emit commands; human approval for tools".

Idag finns bara en platshållare:

- `IAiMechanicService` med `AiMechanicRequest` (fordon, DTC:er, livedata, frysta data) och `AiMechanicResult` (summary + detail).
- `UnavailableAiMechanicService` som ärligt vägrar hitta på råd.
- `AiProviderSettings` med `None / OpenAiCompatible / Local`, API-nyckel endast via namngiven miljövariabel.
- Sidan **AI-mekaniker** är en `PlaceholderPageViewModel`.

Målet är en sida som, på begäran, hämtar en färsk read-only snapshot och visar rangordnade hypoteser med exakt vilka bevis som användes, hur starka de är, och vad man bör kontrollera härnäst – utan att någonsin påstå en fastställd orsak eller skicka en kommando till bilen.

## 2. Mål

| Mål | Kriterie |
|-----|----------|
| Evidensbaserad grund | Regelmotor i `AudiAI.AI` som endast använder fordon, DTC:er och livevärden som faktiskt finns i requesten |
| Rangordning | Hypoteser sorteras på styrka (Stark / Möjlig / Svag); varje hypotes visar bevis och nästa kontroll |
| Ingen påhittad data | Okänd DTC får en generisk, ärlig post – aldrig en påhittad orsak; saknat livevärde gör att regeln hoppas över med "underlag saknas" |
| Snapshot | `DiagnosticSnapshotService` läser VIN (Mode 09), bekräftade/väntande DTC (Mode 03/07) och katalogens PIDs sekventiellt via befintlig `LiveDataService`; ingen trafik utan öppen session |
| UI | Riktig AI-mekaniker-sida: status, knapp "Hämta data och analysera", DTC-lista, sammanfattning, hypoteskort, friskrivning; svenska |
| Valfri LLM | Endast om provider är konfigurerad **och** användaren krysslåter; LLM får bara formulera om regelmotorns hypoteser, aldrig lägga till nya koder/värden |
| Integritet | VIN skickas aldrig till LLM; nyckel läses endast från miljövariabel; ingen data skickas utan aktivt val |
| Kvalitet | Release 0 varningar, hela testsviten grön, appen startar utan FTL, commit per task, push till GitHub |

## 3. Icke-mål / anti-mål

- **Inga fordonstjänster**: AI-mekanikern kan inte rensa felkoder, koda, programmera, aktivera ställdon eller öppna säkerhetsaccess. Den producerar text, inga kommandon.
- **Ingen automatisk analys vid sidvisning**: ingen trafik förrän användaren trycker på knappen. Ingen bakgrundspolling.
- **Inga procentsiffror som låtsas vara sannolikheter**: endast Stark / Möjlig / Svag med motivering.
- **Ingen diagnos som faktum**: varje resultat är en hypotes; sidan säger uttryckligen att den inte ersätter en verkstadsmätning.
- **UDS-DTC i v1**: endast OBD-II P-koder (Mode 03/07) analyseras. UDS-koder visas inte som analyserade förrän de kan mappas säkert.
- **Ingen lagring**: analysen sparas inte i SQLite (fas 8).
- **Ingen lokal LLM (Ollama) i denna omgång**: provider `Local` förblir reserverad och ärligt "ej implementerad".
- **Inga påståenden om A3 8P**: reglerna är generella OBD-II-mönster, märkta som heuristik, och on-car-gaten ligger kvar.

## 4. Begränsningar

- `AudiAI.Core` får inga projekt- eller paketreferenser. Nya modeller är rena records/enums.
- `AudiAI.AI` refererar endast `AudiAI.Core` (som idag).
- Snapshot måste gå genom `LiveDataService` och dess `SemaphoreSlim`; inga parallella förfrågningar, en åt gången.
- En session i taget; AI-sidan öppnar aldrig en anslutning själv.
- `TreatWarningsAsErrors=true`; xUnit-analyzers är fel (t.ex. ingen `Assert.Null` på value types, ingen blockande `.Wait()`).
- sv-SE i all UI-text.

## 5. Tillvägagångssätt som övervägdes

| Alternativ | Bedömning |
|------------|-----------|
| A. Endast regelbaserad, offline | Ärlig och testbar, men blir en smal uppslagsbok utan djupare formulering |
| B. Endast LLM via OpenRouter | Bred kunskap, men kräver nyckel/nät, kostar per analys och kan hitta på koder eller värden; svår att verifiera utan bil |
| **C. Hybrid: regelmotor först, valfri LLM ovanpå (vald)** | Fungerar utan nyckel, är testbar, och LLM kan endast förfina befintliga hypoteser – inte lägga till fakta |
| D. Lokal LLM via Ollama | För tung installation och för stor okänd faktor nu; kan bli ett senare tillägg |

## 6. Arkitektur

```
App (WPF)
  AiMechanicViewModel
    ├─ DiagnosticSnapshotService (Communication)  → färsk read-only snapshot
    ├─ IAiMechanicService (AI)                    → analys
    └─ AiProviderSettings                         → om/när LLM används

Communication
  DiagnosticSnapshotService
    └─ LiveDataService (befintlig gate)
         ├─ Mode 09 VIN
         ├─ Mode 03 bekräftade DTC
         ├─ Mode 07 väntande DTC
         └─ Mode 01 livedata för katalogens sensorer

AI
  DiagnosticKnowledgeBase      (svenska beskrivningar + regeldefinitioner)
  RuleBasedAiMechanic          (deterministisk rangordning)
  AiMechanicService            (orkestrerar regler + valfri LLM)
  OpenAiCompatibleAiMechanic   (HTTP mot valfri OpenAI-kompatibel endpoint, hård validering)
```

### 6.1 Nya Core-modeller

```csharp
public enum AiHypothesisStrength { Strong, Possible, Weak }

public sealed record AiHypothesis(
    string Id,                         // stabil regel-id, t.ex. "misfire.vacuum-leak"
    string Title,                      // svensk rubrik
    AiHypothesisStrength Strength,
    string Reasoning,                  // varför, i löptext
    IReadOnlyList<string> Evidence,    // exakta DTC:er/värden som användes
    IReadOnlyList<string> NextChecks,  // manuella kontroller, inga kommandon
    IReadOnlyList<string> RelatedCodes);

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
```

`AiMechanicResult` utökas additivt:

```csharp
public sealed record AiMechanicResult(
    bool Available,
    string Summary,
    string? Detail = null,
    IReadOnlyList<AiHypothesis>? Hypotheses = null,
    string Provider = "lokal regelmotor",
    IReadOnlyList<string>? Observations = null);
```

`Available` behåller betydelsen "en analys finns att visa"; `UnavailableAiMechanicService` returnerar fortsatt `false`.

### 6.2 Regelmodell

- Varje regel har ett stabilt id, en rubrik, vilka DTC:er den matchar, vilka sensorer den behöver, samt en funktion som ger styrka + bevis.
- Styrka är deterministisk: antal uppfyllda villkor och hur långt ett värde ligger från gränsen. Inga slumptal, inga procentsatser.
- Regler som kräver ett livevärde som saknas hoppas över och listas som "underlag saknas: <sensor>" i stället för att gissa.
- Kända regelgrupper i v1:
  - **Misständning** (P0300, P0301–P0304): vakuumläckage, tändning (stift/spolar), bränsletillförsel, MAF, mekanisk kompression.
  - **Mager blandning** (P0171/P0174): vakuumläckage, MAF, bränsletryck/filter, lambdasond, avgasläckage.
  - **Katalysator** (P0420/P0430): åldrad katalysator, avgasläckage, nedre lambdasond.
  - **Termostat/kylvätska** (P0128): termostat öppen, givare.
  - **Insugstemp** (P0112/P0113): givare/kablage.
  - **EVAP** (P0440/P0442/P0455): tanklock, purge-ventil, slangar.
  - **Tomgång** (P0507): vakuumläckage, gasspjäll.
  - **Okänd kod**: generisk post med kod + status + "ingen specifik regel ännu", aldrig påhittad orsak.
- Utan DTC:er visas observationer från livedata (t.ex. låg batterispänning, låg kylvätsketemp) som **observationer**, inte som hypoteser.
- Tröskelvärden centraliseras i `RuleThresholds` med kommentar om att de är generella OBD-II-heuristiker, inte A3-specifika fakta.

### 6.3 Snapshot

`DiagnosticSnapshotService.CaptureAsync(...)`:

1. `AttachAsync()` – ansluter endast till redan öppen session.
2. Utan session: `Disconnected`, ingen trafik, inga påhittade värden.
3. VIN via Mode 09 (fel får bli `null` med ärlig text; analysen kan köras utan VIN).
4. Bekräftade DTC (Mode 03) och väntande DTC (Mode 07).
5. Livedata för katalogens PIDs via `ReadSensorsAsync` (sekventiellt, samma gate).
6. Endast `ReadingStatus.Live` blir `SensorReading`; Unsupported/Error/Disconnected utesluts och räknas som "underlag saknas".

VIN finns i snapshoten för visning, men `OpenAiCompatibleAiMechanic` får en sanerad kopia utan VIN.

### 6.4 Valfri LLM – valfri leverantör eller helt lokal

Designen låser sig **inte** till OpenRouter. Klienten talar OpenAI:s chat-completions-format och
endpoint/modell/nyckel är konfiguration, inte kod:

| Miljövariabel | Exempel | Betydelse |
|---|---|---|
| `AUDI_AI_PROVIDER` | `openai` eller `local` | `none`/tomt = endast regelmotor |
| `AUDI_AI_ENDPOINT` | `https://openrouter.ai/api/v1/chat/completions` | valfri OpenAI-kompatibel URL |
| `AUDI_AI_MODEL` | `openai/gpt-4o-mini`, `qwen2.5:7b` | modellnamn hos vald leverantör |
| `AUDI_AI_API_KEY_ENV` | `AUDI_AI_OPENROUTER_KEY` | namnet på variabeln som håller nyckeln |

Samma klient fungerar alltså med OpenRouter, OpenAI, Groq, DeepSeek, Mistral eller en lokal
server (Ollama/LM Studio) – byt bara endpoint, modell och nyckel. För lokal server kan nyckeln
utelämnas.

- **Kostnad:** regelmotorn är alltid gratis och offline. Ett LLM-anrop sker **endast** när
  användaren kryssar "Använd AI-formulering" och trycker på analysera. En analys är ett enda
  anrop med några tusen tokens; med en billig modell blir det normalt ett litet belopp per
  analys, men exakt pris bestäms av vald leverantör och modell. Inget anrop sker automatiskt.
- **Egen nyckel:** nyckeln ligger aldrig i kod, databas eller settings-fil – bara i den
  miljövariabel användaren väljer. Den kan bytas när som helst utan att bygga om appen.
- **Lokal AI:** en lokal OpenAI-kompatibel server (t.ex. Ollama på `http://localhost:11434/v1`)
  kan användas helt utan kostnad per anrop. Krav: tillräckligt med RAM/VRAM och en modell som
  klarar svenska och JSON. Lokala modeller är svagare på strukturerat svar; därför är
  regelmotorn alltid källan till hypoteser, styrka och bevis, och LLM:en får bara formulera om.
- `AiProviderSettings.FromEnvironment()` läser variablerna ovan. `IsConfigured` kräver provider
  + endpoint + modell; nyckeln kontrolleras först vid anrop och lagras aldrig.
- Anropet sker endast när användaren kryssar "Använd AI-formulering (skickar diagnostikdata)".
  Standard är av.
- LLM får endast returnera `{ summary, hypotheses: [{ id, reasoning, nextChecks }] }`.
  - `id` måste matcha en hypotes som regelmotorn redan producerat; okända id:n kastas.
  - Styrka, bevis och relaterade koder behålls från regelmotorn.
  - Alla DTC-koder i svaret måste finnas i requesten; annars förkastas hela LLM-svaret.
- Timeout ~20 s och cancellation. Vid fel, ogiltig JSON eller misstänkt innehåll: visa
  regelmotorns resultat och en ärlig rad om att AI-formuleringen inte kunde användas.
- Prompten innehåller fordon (märke/modell/år/motor), DTC:er med status, och PID-nyckel/värde/enhet.
  Aldrig VIN, sessions-id eller filvägar.

### 6.5 UI

Sidan **AI-mekaniker** ersätter placeholdern:

```
[ Statuskort ]
  "Ingen öppen session" / "Redo – hämta data" / "Analys klar 14:32:05"
  provider: "Lokal regelmotor" eller "AI-formulering (vald leverantör)"
  kryssruta: "Använd AI-formulering (skickar diagnostikdata)"  [endast om konfigurerad]

[ Knapp: Hämta data och analysera ]   [ DTC-chips ]

[ Sammanfattning ]

[ Hypotes 1 · STARK ]
  rubrik
  motivering
  Bevis: • P0171 • Långtidsbrim +18,0 % • Kylvätska 88 °C
  Kontrollera: • vakuumslangar • insugspackning • vevhusventilation

[ Hypotes 2 · MÖJLIG ] ...

[ Friskrivning: hypoteser, inte fastställd diagnos; inga kommandon skickas ]
```

- Knappen är disabled utan öppen session; statusraden säger "Frånkopplad – anslut via Gränssnitt".
- Ingen analys startar automatiskt när sidan visas.
- Alla strängar sv-SE; stilen återanvänder `CardBorder`, `CardTitle`, `Caption` och DTC-chip från OBD-II-vyn.
- Vid analys pågår: knappen visar "Analyserar…" och är disabled; ingen parallell körning.

## 7. Teststrategi

| Område | Tester |
|--------|--------|
| Regelmotor | P0300 + positivt bränsletrim → vakuumhypotes stark; P0300 + normala trims → tändning starkare; P0171 → mager blandning; P0420 → katalysator; okänd kod → generisk post |
| Ärlighet | Hypoteser refererar endast DTC:er som finns i requesten; saknat livevärde ger "underlag saknas"; tom request ger "inga felkoder" utan påhittade orsaker |
| Snapshot | Utan session → Disconnected och noll anrop; med fake-klient → VIN/DTC/PID samlas; endast Live blir SensorReading |
| LLM | Fake HTTP: giltigt svar merkar formulering; okänt id kastas; påhittad DTC förkastas; trasig JSON → fallback; VIN finns aldrig i skickad body; nyckel läses från env; lokal endpoint utan nyckel fungerar |
| ViewModel | Ingen session → knapp disabled, ingen trafik; analys fyller hypoteser; providertext; kryssruta av som standard |
| XAML/DI | `AiMechanicView` laddas; DI-validering; MainViewModel-navigering |

## 8. Milstolpar (implementeras i denna ordning)

1. **Core + regelmotor**: modeller, kunskapsbas, `RuleBasedAiMechanic`, tester. Commit.
2. **Snapshot**: `DiagnosticSnapshotService` + tester med fake-klient. Commit.
3. **UI**: riktig `AiMechanicViewModel` + `AiMechanicView`, DI, navigering, tester. Commit.
4. **Valfri LLM**: `AiProviderSettings.FromEnvironment`, `OpenAiCompatibleAiMechanic` (moln eller lokal endpoint), orkestrering, fake-HTTP-tester. Commit.
5. **Docs + slutverifiering**: DEVELOPMENT.md/README, Release 0 varningar, hela sviten, app-start utan FTL, push.

Steg 1–3 är kärnan och fungerar utan nyckel. Steg 4 kan senareläggas utan att övriga delar påverkas.

## 9. Risker och motåtgärder

| Risk | Motåtgärd |
|------|-----------|
| Reglerna är generella och kan peka fel på BGU | Märk som heuristik, visa bevis, kräv manuell kontroll; verifiera mot bilen senare |
| LLM hittar på koder/värden | Endast formulering av befintliga hypoteser; id- och kodvalidering; fallback till regler |
| Integritetsläckage | VIN saneras bort; endast diagnostikdata; opt-in; nyckel i miljövariabel |
| Långsam snapshot (många PIDs) | Sekventiellt men avbrytbart; tydlig "Analyserar…"; timeout per läsning som idag |
| Ingen bil att verifiera mot | Allt testas mot simulator/fakes; on-car-gaten kvarstår och dokumenteras |

## 10. Godkännande

Designen är klar att bli implementationsplan när användaren godkänner:

- alternativ C (regelmotor först, valfri LLM ovanpå),
- att AI-sidan hämtar en färsk snapshot på knapptryck i stället för att polla,
- att VIN aldrig skickas till en extern AI-leverantör.
