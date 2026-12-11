# Design: Fas 4 – Livedata (OBD-II read-only: live-PIDs, VIN, DTC:er)

**Datum:** 2026-12-11  
**Projekt:** AUDI AI DIAGNOSTIC (fas 4 enligt roadmap i DEVELOPMENT.md)  
**Status:** Förslag – väntar på användarens godkännande  
**Valt tillvägagångssätt:** B – egen "Livedata"-sida (se avsnitt 5)

---

## 1. Intent och varför

Roadmapens fas 4 är "OBD-II read-only: VIN, ECU-id, DTCs, PIDs, live data" med gate "verifierad på riktig A3 8P". Fas 6 (live-grafer) bygger på att fas 4 har en verifierad datakälla. Idag finns OBD-II-vyn med engångsknappar per PID och batterikortet på Dashboard som pollar PID 0x42 var 2:a sekund – men det finns ingen sida där flera sensorer pollas kontinuerligt och visas som live-brickor, och VIN/DTC:er saknar UI helt (de finns bara i `ObdIIService`).

Användaren vill ha en dedikerad Livedata-sida där live-värden från bilen visas löpande, plus möjlighet att läsa VIN och felkoder – allt read-only över den befintliga J2534/VAS-kedjan.

## 2. Mål

| Mål | Kriterie |
|-----|----------|
| Ny navigationssida "Livedata" | Start/stopp av polling, "Läs nu"-knapp, bricka per sensor i katalogen med senaste värde + status |
| Live-polling | Serialiserad läsning av alla katalog-PIDs var 2:a sekund, bara vid öppen session |
| Status per sensor | Live / Stöds ej / Fel / Frånkopplad – aldrig ett gammalt värde efter frånkoppling eller fel |
| VIN + DTC:er i UI | Knappar på OBD-II-vyn: VIN (Mode 09 PID 0x02), bekräftade (Mode 03) och väntande (Mode 07) felkoder |
| Korrekt avkodning | Special-PIDs (0x03, 0x14–0x15, 0x1C, 0x26) får egna decoders; linjära PIDs via befintlig raw×skala+offset |
| Simulator | Alla katalog-PIDs svarar i SimulatedPassThru så tester och manuell smoke fungerar utan bil |
| Endast läsning | Inga Mode 04, ingen ECU-programmering/kodning/aktivering/security access, ingen Battery Adaptation |
| Kvalitet | Release-bygge 0 varningar (TreatWarningsAsErrors), hela testsviten grön, appen startar, svenska strängar |

## 3. Icke-mål / anti-mål

- Inga grafer ännu (fas 6 – "Live charts", gated på fas 4-dataksällan).
- Ingen ny transport eller bryggprotokolländring (v2 ligger kvar, additive som tidigare).
- Ingen auto-connect; Livedata-sidan ansluter bara till en redan öppnad session och skickar ingen trafik annars.
- En session i taget; J2534 och VAS blandas aldrig.
- Inga påhittade värden: en bricka utan färsk läsning visar "–".
- Ingen SQLite-lagring av live-värden än (fas 8 historik); mätningar kan sparas som JSON som idag.

## 4. Begränsningar

- `AudiAI.Core` får inga projekt-/paketreferenser.
- All trafik går via befintlig `IOBDIIClient` (`SessionObdIIClient`) → `IDiagnosticSessionManager` → J2534-brygga eller VAS 6154. VAS 6154-kompabilitet följer automatiskt (timeout → Fel).
- WPF + CommunityToolkit.Mvvm; `DispatcherTimer` på UI-tråden; sv-SE-strängar.
- Seriella förfrågningar: en `SemaphoreSlim(1,1)`-gate så live-polling aldrig går parallellt med andra diagnostikförfrågningar på samma kanal.

## 5. Tillvägagångssätt som övervägdes

| Alternativ | Bedömning |
|------------|-----------|
| A. Live-kort direkt på Dashboard | Avvisad: gör Dashboard trång, ingen historik/översikt |
| **B. Egen "Livedata"-sida (vald)** | Tydlig fas-4-yta, blir verifierad datakälla för fas 6, återanvänder katalog + mönstret från BatteryVoltageService |
| C. Bara utöka OBD-II-vyn med live-läge | Avvisad: ingen riktig live-översikt, tabell växer obegränsat |

VIN/DTC-knappar (engångsläsningar) läggs på den befintliga OBD-II-vyn; live-pollarna på den nya sidan.

## 6. Arkitektur

```
AudiAI.App.ViewModels.LiveDataViewModel  (ny navigationspost "Livedata")
   ├─ DispatcherTimer 2 s → LiveDataService.ReadAsync(sensors)
   ├─ ObservableCollection<LiveSensorTile> (Namn, ValueText, Enhet, Status)
   └─ Kommandon: StartPolling, StopPolling, ReadNow

AudiAI.App.Views.LiveDataView.xaml  (ny)
   └─ Brickrutnät (ItemsControl/WrapPanel) + start/stopp + statusrad

AudiAI.Communication.ObdII.LiveDataService  (ny, samma mönster som BatteryVoltageService)
   ├─ SemaphoreSlim(1,1) gate – serialiserat, aldrig parallella förfrågningar
   ├─ ReadAsync(sensors) → per-PID LiveSensorReading (Value satt endast vid Live)
   ├─ ReadSupportedPidsAsync (bitmap 0x00/0x20/0x40/0x60)
   ├─ ReadVinAsync (Mode 09 PID 0x02)
   └─ ReadDtcsAsync (Mode 03 / 07) → DtcRecord-lista
   └─ IOBDIIClient (SessionObdIIClient) – ansluter bara till öppen session;
      ingen session → Disconnected utan någon trafik

AudiAI.Core.ObdII.ObdIIProtocol
   └─ DecodePidValue(pid, data, scale, offset) – ny overload:
      special-PIDs (0x03 bitfield, 0x14–0x1B O2 B*0.005, 0x1C lookup, 0x26 A*3),
      annars linjär big-endian raw*scale+offset (bakåtkompatibel overload kvar)

AudiAI.Core.Models
   ├─ ReadingStatus { Live, Unsupported, Disconnected, Error }
   ├─ LiveSensorReading { Key, DisplayName, Unit, Status, Value?, Message?, ReadUtc }
   └─ SensorDefinition får valfritt fält Decode (ObdPidDecode) för special-PIDs

AudiAI.Vehicle.ObdSensorCatalogue
   └─ Markera special-PIDs med Decode; lägg till några vanliga PIDs
      (0x04 last %, 0x0E tändförställning, 0x21 sträcka med MIL, 0x46 lufttemp, 0x51 bränsletyp)

SimulatedPassThru: alla katalog-PIDs får simulerade svar
```

### Ansvarsfördelning

| Komponent | Ansvar |
|-----------|--------|
| `ObdIIProtocol` | Avkodning (linjär + special-PIDs), kastar `ObdIIProtocolException` vid ogiltigt svar |
| `LiveDataService` | Serialiserad read-only-läsning över `IOBDIIClient`; statusklassificering (negativt svar → Unsupported, timeout → Error); aldrig stale-värden |
| `ObdSensorCatalogue` | Sensordefinitioner inkl. Decode-k kind |
| `LiveDataViewModel` / `LiveDataView` | Polling-timer, brickor, start/stopp |
| `ObdIIViewModel` | Befintliga PID-knappar + nya VIN/DTC-knappar via LiveDataService |
| `SimulatedPassThru` | Simulerade svar för hela katalogen |

### Statusklassificering i LiveDataService (samma regler som BatteryVoltageService)

- Ingen öppen session (även efter attach-försök) → alla sensorer `Disconnected`, **noll skickade förfrågningar**.
- Negativt ECU-svar (`negative response` i meddelandet, t.ex. `7F 01 31`) → `Unsupported` ("Stöds ej").
- Timeout/kommunikationsfel → `Error` ("Fel").
- `ObdIIProtocolException` vid avkodning → `Error`.
- `Value` sätts **endast** vid `Live`; UI visar annars "–"/"N/A".

## 7. Filer

### Skapa

| Fil | Ansvar |
|-----|--------|
| `src/AudiAI.Core/Models/ReadingStatus.cs` | Enum Live/Unsupported/Disconnected/Error + `LiveSensorReading` |
| `src/AudiAI.Core/ObdII/ObdPidDecode.cs` | Enum för special-avkodning |
| `src/AudiAI.Communication/ObdII/LiveDataService.cs` | Serialiserad read-only OBD-II-tjänst |
| `src/AudiAI.App/ViewModels/LiveDataViewModel.cs` | Polling + brickor |
| `src/AudiAI.App/ViewModels/LiveSensorTile.cs` | Brick-VM (observable props) |
| `src/AudiAI.App/Views/LiveDataView.xaml(.cs)` | Ny sida |
| `src/AudiAI.App/Converters/ReadingStatusToBrushConverter.cs` | Färg per status (key `ReadingStatusBrush`) |
| `tests/AudiAI.Tests/ObdII/LiveDataServiceTests.cs` | Serialisering, frånkopplad, unsupported, timeout, VIN, DTC:er, bitmap |
| `tests/AudiAI.Tests/ObdII/LivePidDecodeTests.cs` | Special-PIDs + linjär regression + felhantering |
| `tests/AudiAI.Tests/LiveDataViewModelTests.cs` | Start/stopp, uppdatering, ingen stale vid frånkoppling |
| `docs/superpowers/specs/2026-12-11-fas4-livedata-design.md` | Detta dokument |

### Modifiera

| Fil | Ändring |
|-----|---------|
| `src/AudiAI.Core/ObdII/ObdIIProtocol.cs` | Ny `DecodePidValue(pid, data, scale, offset)` overload med special-PIDs |
| `src/AudiAI.Core/Models/SensorDefinition.cs` | Valfritt `Decode`-fält |
| `src/AudiAI.Vehicle/ObdSensorCatalogue.cs` | Decode på special-PIDs + nya PIDs (0x04, 0x0E, 0x21, 0x46, 0x51) |
| `src/AudiAI.Communication/Bridge/SimulatedPassThru.cs` | Svar för hela katalogen |
| `src/AudiAI.App/ViewModels/ObdIIViewModel.cs` | VIN/DTC-knappar via LiveDataService |
| `src/AudiAI.App/Views/ObdIIView.xaml` | Knappar för VIN, bekräftade + väntande DTC:er, resultatvisning |
| `src/AudiAI.App/ViewModels/MainViewModel.cs` | Ny navigationspost "Livedata"; PhaseLabel → "Fas 4 · skrivskyddad" |
| `src/AudiAI.App/ViewModels/DashboardViewModel.cs` | Fas 4 flyttas från "Återstår" till "Klart i denna fas"; PhaseNotice uppdateras |
| `src/AudiAI.App/App.xaml` | Registrera `ReadingStatusBrush` |
| `src/AudiAI.App/App.xaml.cs` | DI: LiveDataService, LiveDataViewModel, ObdIIViewModel via tjänsten |
| `tests/AudiAI.Tests/ViewXamlTests.cs` | Ladda LiveDataView + uppdaterad ObdIIView |
| `tests/AudiAI.Tests/ObdII/ObdIIViewModelTests.cs`, `ObdIIE2ETests.cs`, `SimulatedEcuTests.cs`, `Vehicle/ObdSensorCatalogueTests.cs` | Uppdatera efter ändringar |

### Konsolidering

`AudiAI.Vehicle.ObdII.ObdIIService` konsolideras i `LiveDataService` (samma read-only-metoder, statusbaserade istället för undantag, serialiserade). Dess tester flyttas till `LiveDataServiceTests` med samma täckning. `BatteryVoltageService` lämnas orörd (fungerar, egna tester).

## 8. Testplan

- **LiveDataServiceTests**: frånkopplad utan session → Disconnected + 0 skickade; serialisering (max 1 samtidig förfrågan vid 5 parallella ReadAsync); live-värden avkodas rätt; negativt svar → Unsupported; timeout → Error; blandad batch (en unsupported bland live); VIN; DTC:er Mode 03/07; bitmap 0x00–0x60.
- **LivePidDecodeTests**: 0x14 två byte → B×0.005 V; 0x03 bitfield; 0x1C lookup-värde; 0x26 → A×3 kPa; linjär regression 0x0C/0x10/0x42/0x44; fel: fel mode/PID, för få byte, null.
- **LiveDataViewModelTests**: StartPolling → brickor får Live-värden; StopPolling → inga fler uppdateringar; session stängs → Frånkopplad och värden rensas (inga stale); Unsupported → "Stöds ej"; Error → "Fel".
- **Katalog/simulator**: varje katalog-PID har unika nycklar, giltigt PID-intervall och Decode satt där det behövs; SimulatedPassThru svarar på **alla** katalog-PIDs (E2E-skydd).
- **ViewXamlTests**: alla vyer inklusive nya LiveDataView laddar på STA-tråd.

## 9. Verifiering innan klart

1. `dotnet build AudiAIDiagnostic.sln -c Release` → 0 varningar.
2. `dotnet test AudiAIDiagnostic.sln -c Release` → alla gröna.
3. Bryggans simulator-smoke med nya PIDs (t.ex. `010C`, `0105`, `0142`).
4. Appen startar utan FTL i loggen; Livedata-sidan visar Frånkopplad utan session.
5. Mot riktig bil (kabel i, tändning på): Livedata pollar och visar rpm/hastighet/kylvätska live – detta är roadmap-gaten för fas 4.

## 10. Öppet för byggaren

- Exakt utseende på brickorna (storlek/typsnitt) – UI-detalj, byggaren får välja inom befintliga styles.

## 11. Beslut efter builder-check (2026-12-11)

1. **Special-PID-avkodning hålls numerisk i Core.** `DecodeSensorValue` returnerar alltid `double` (råkod för LookupByte-PIDs). Svensk visningstext för 0x03/0x1C/0x51 mappas i App-lagret (LiveDataViewModel), inte i Core.
2. **Live-loopen pollar hela katalogen varje cykel** (alla PIDs med `ObdPid != null`); "Stöds ej" sätts per PID via negativt svar, inte via bitmap. Bitmap (0x00/0x20/0x40/0x60) läses bara av "Läs alla stödda PIDs" på OBD-II-vyn.
3. **Per-förfrågan timeout 2 s** (samma som ObdIIService). Timern hoppar över ett tick om en cykel fortfarande kör (skip-if-busy via Interlocked-flagga i VM), så pollingen aldrig köar upp sig.
4. **Katalogposter med `ObdPid = null`** (t.ex. misfire.total, Mode 06) finns kvar i katalogen men filtreras bort från live-rutnätet.
5. **`ObdIIService.cs` tas bort** (död kod – ingen referens i src eller tester). Alla dess read-only-metoder, inklusive Mode 02 frysbild, flyttas till `LiveDataService` med statusbaserade resultat; täckningen flyttas till `LiveDataServiceTests`.
6. **VIN**: ISO-TP-reassemblering finns redan i `J2534NativeApi.ReadMsgs`, så multi-frame svar når appen helt. `ReadVinAsync` hanterar räknarbyten (`49 02 01 <17 ASCII>`) genom att hoppa över första byte när svaret är 18 byte med litet värde, och trimmar '\0'.
7. **En gate för all OBD-II-trafik i UI:t**: hela `ObdIIViewModel` (även per-PID-knapparna) går via `LiveDataService`. Pollingen stoppas när användaren navigerar bort från Livedata-sidan (ingen bakgrundstrafik på andra sidor).
