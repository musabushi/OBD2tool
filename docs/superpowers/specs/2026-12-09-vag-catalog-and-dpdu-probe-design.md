# VAG-katalog i appen + D-PDU-probe — design

**Datum:** 2026-12-09
**Projekt:** AUDI AI DIAGNOSTIC
**Status:** Godkänd design (väntar på plan)
**Beslut av användaren:** artikelnummer anges manuellt; alla tre delar byggs i ordningen 1 → 2 → 3.

---

## 1. Varför

VCDS-läsaren finns nu som bibliotek (`AudiAI.Vehicle.Vag`) och är verifierad mot den lokala
installationen, men den syns inte i appen. Samtidigt är VAS 6154-vägen blockerad på att vi
aldrig verifierat att VW:s D-PDU API svarar. Tre saker behövs:

1. Ett sätt att i appen slå upp mätblock för en ECU när artikelnumret är känt.
2. En katalog att bläddra i per chassi (Audi, Seat, Skoda, VW m.fl.).
3. Ett litet, separat probe-program som bara frågar D-PDU API:t vilka moduler som finns.

Del 1 och 2 är samma sida med två lägen. Del 3 är ett fristående konsolprogram utanför appen.

---

## 2. Mål och icke-mål

**Mål**

- Visa riktiga mätblocksdefinitioner från användarens egen VCDS-installation.
- Göra det tydligt när data saknas, är krypterad eller inte kan lösas upp.
- Verifiera om `PDUAPI_VW.dll` svarar på `PDUConstruct` och `PDUGetModuleIds` — utan biltrafik.

**Icke-mål**

- Ingen avkodning av rådata till fysiska värden (skalningsformler saknas i `.lbl`).
- Ingen kodning, adaptation, aktivering eller säkerhetsåtkomst.
- Ingen ändring i VCDS, ODIS, drivrutiner eller Windows.
- Ingen automatisk inläsning av artikelnummer från VCDS-loggar eller OBD (beslut: manuellt).
- Ingen mappväljare i UI:t; sökvägen auto-upptäcks och kan överstyras i `settings.json`.
- Fristående `.clb`-filer listas inte som egna rader (de kan inte läsas); de syns bara som
  omdirigeringsmål med markeringen "krypterad".

**Anti-mål**

- Att visa ett mätblock som om det vore avläst när det bara är en definition.
- Att gissa en skalning eller ett artikelnummer.
- Att appen någonsin öppnar en anslutning till bilen från den nya sidan.

---

## 3. Vägval

### 3.1 Del 1 + 2: en sida eller två?

| Alternativ | Fördel | Nackdel |
| --- | --- | --- |
| **En sida "VAG-katalog" med två lägen (vald)** | Delar status, sökfält och tabell; mindre kod | Sidan får två ingångar |
| Två sidor (artikelnummer / chassi) | Tydligare var för sig | Dubblerad status och tabell |
| In i Fordonssidan | Nära profilen | Fordonssidan är statisk spec, inte datautforskning |

**Valt:** en sida, `vag`, med artikelnummer-sökning överst och chassibläddring under.

### 3.2 Källa till artikelnummer

| Alternativ | Bedömning |
| --- | --- |
| **Manuell inmatning (vald)** | Ärligt, fungerar direkt, ingen biltrafik |
| VCDS `AutoScan.txt`/`Scans` | Bekvämt men kräver att användaren kört VCDS först; kan läggas till senare |
| OBD Mode 09 Calibration ID | CALID är inte ett VAG-artikelnummer; osäker matchning — avråds |

### 3.3 Probe: hur anropa D-PDU API:t?

| Alternativ | Bedömning |
| --- | --- |
| **P/Invoke direkt mot `PDUAPI_VW.dll` (valt)** | Följer ISO 22900-2; ingen tredjepartskod; separat process |
| Softings `PDUAPI_DotNetIF.dll` | .NET Framework 4.0, Softing-specifik konfiguration; inte VW-modulen |
| Köra `VW_D-PDU_API_Tester.exe` | Kan initiera anslutning; inte skrivskyddat nog |

---

## 4. Del 1 + 2: VAG-katalog

### 4.1 Sökväg och inställning

- Ny nyckel i `AppSettings`: `VcdsLabelsPath` (string?).
- Upplösning: inställningens värde om satt och katalogen finns, annars
  `C:\Ross-Tech\VCDS\Labels`.
- `SettingsViewModel` visar upplöst sökväg (eller "hittades inte").
- Antalet krypterade `.clb` räknas genom kataloggenomsökning i `VagCatalogViewModel` och
  redovisas i statusraden; biblioteket indexerar dem inte.
- Ingen mappväljare; överstyrning sker i `%LOCALAPPDATA%\AudiAIDiagnostic\settings.json`.

### 4.2 `VagCatalogViewModel` (App-lagret)

Beroenden: `VehicleProfile`, `VagLabelLibrary`.

**Tillstånd**

| Egenskap | Innehåll |
| --- | --- |
| `LibraryStatus` | t.ex. "1 189 label-filer · 1 818 krypterade .clb kan inte läsas" |
| `IsAvailable` | om katalogen hittades |
| `PartNumber`, `EngineCode` | inmatning |
| `Chassis` | förvalt från profilen ("8P" ur "A3 8P"), redigerbart |
| `StatusText` | resultat av senaste sökning, alltid ärligt formulerad |
| `LabelFiles` | `VagLabelEntry` för valt chassi |
| `SelectedLabel` | vald fil |
| `Groups` | mätblock för vald/upplöst fil |
| `Redirects` | omdirigeringar för vald fil |
| `HasGroups`, `HasRedirects` | styr vyns paneler |

`VagLabelEntry` är en liten visningsmodell: `Id`, `IsRedirectOnly`, `RedirectCount`,
`DisplayName` (t.ex. "8P-09 · omdirigering (13)").

**Kommandon**

- `SearchByPartNumberCommand` — anropar en ny metod i biblioteket,
  `ResolveByPartNumber(partNumber, engineCode, chassisHint)`:
  1. Direkt filnamnsmatchning (`FindByPartNumber`: exakt med motorkod, exakt id, artikelprefix).
     Om filen bara är en omdirigering följs den med samma nummer.
  2. Om `Chassis` är ifyllt: `ResolveByChassis` som snabbväg.
  3. Annars genomsöks alla indexerade `.lbl`-filers omdirigeringar. Högsta
     `MatchStrength` vinner (exakt indexbokstav slår artikelprefix); lika starka träffar
     avgörs av fil-id i bokstavsordning så resultatet blir stabilt.
  Hittas inget visas "Ingen label-fil matchar …" och inga gamla rader ligger kvar.
- `BrowseChassisCommand` — fyller `LabelFiles` via `FindByChassis(Chassis)`.
- `OpenSelectedLabelCommand` — laddar vald fil; visar `Groups` eller `Redirects`.
- `ResolveSelectedCommand` — följer omdirigering från vald fil med `PartNumber`/`EngineCode`.

Genomsökningen i steg 3 kostar en inläsning av 1 189 små filer första gången (biblioteket
cachar dem). Det är acceptabelt för en manuell sökning och kräver ingen förhandsindexering.
Ett explicit `Chassis` gör sökningen snabbare men är aldrig ett krav — exempelfältet i
skissen (`8P0 907 279 C`) måste hitta Highend-filen även med tomt chassi.

**Regler**

- Varje lista töms innan den fylls; ingen gammal data ligger kvar.
- Inga undantag läcker till UI:t: fil-I/O fångas och blir `StatusText`.
- Ingen anslutning, ingen session, ingen hårdvara.

### 4.3 Vyn (skiss)

```
┌ VAG-KATALOG ─────────────────────────────────────────────────────────┐
│ 1 189 label-filer · 1 818 krypterade .clb visas inte                  │
├──────────────────────────────────────────────────────────────────────┤
│ Artikelnummer [8P0 907 279 C      ]  Motorkod [    ]  [ Sök ]        │
│ Chassi        [8P ]  [ Bläddra ]                                     │
├───────────────────┬──────────────────────────────────────────────────┤
│ 8P-09 · omdir (13)│  (a) vald fil är omdirigering:                   │
│ 8P-10 · omdir (5) │      REDIRECT → 8P0-907-279-23-H  (8P0-907-279-C)│
│ 8P-15 · omdir (2) │      [ Lös upp med artikelnummer ]                │
│                   │  (b) vald fil har block:                         │
│                   │      001 – Parking Lights                        │
│                   │        1 Left Front Parking Light                │
│                   │        2 …                                       │
└───────────────────┴──────────────────────────────────────────────────┘
```

Mörkt tema och befintliga stilar (`CardBorder`, `CardTitle`, `Caption`) återanvänds.
Ingen ny färg- eller typografisk profil.

### 4.4 DI och navigation

- `VagLabelLibrary` registreras som singleton via factory som läser sökvägen ur `AppSettings`.
- `VagCatalogViewModel` registreras som singleton.
- `MainViewModel` får en ny sida: `new NavigationEntry("vag", "VAG-katalog", "▦", vag)`.
- Sidan har ingen `RefreshStateAsync` — den rör ingen session.

---

## 5. Del 3: D-PDU-probe

### 5.1 Projekt

`tools/AudiAI.VwDpduProbe/` — konsol, `net10.0`, inga projekt-/paketreferenser, samma
varningsregler som resten (0 varningar). Läggs i solution så att bygget verifierar den.
Programmet refererar aldrig WPF och anropas aldrig av appen.

### 5.2 Kommandoargument

| Argument | Beteende |
| --- | --- |
| *(inget)* | Fas 1: `PDUConstruct` → `PDUDestruct`, skriv status |
| `--modules` | Fas 2: även `PDUGetModuleIds`, validera och lista moduler |
| `--dll <sökväg>` | Annan DLL (standard `C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll`) |
| `--help` | Användning |

`PDUModuleConnect`, `PDUConnect`, `PDUCreateComLogicalLink` och allt som kan ge biltrafik
**anropas aldrig**. Programmet skriver ut det explicit.

### 5.3 Validering före dereferering

Vi har exakta strukturer och item-typvärden från den lokala headern
`C:\Program Files\Softing\D-PDU API\11.32.002\PDUAPI_Demonstrator\pdu_api.h`:

- `PDU_IT_MODULE_ID = 0x1600`, `PDU_IT_RSC_ID = 0x1400`
- `PDU_MODULE_ITEM { ItemType; NumEntries; pModuleData }`
- `PDU_MODULE_DATA { ModuleTypeId; hMod; pVendorModuleName; pVendorAdditionalInfo; ModuleStatus }`

Probe-programmet läser `ItemType`/`NumEntries` **innan** den rör någon pekare och stoppar med
"layout mismatch" om värdena inte är rimliga (ItemType fel eller NumEntries > 64). Detta är
viktigt eftersom Softings wrapper-header och ISO 22900-2 skiljer sig i ett par signaturer;
vi väljer ISO-formen och verifierar i stället för att lita blint.

Eftersom programmet är en egen process kan en felaktig signatur som mest krascha proben —
aldrig appen.

### 5.4 Utdata

```text
DLL: C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll
Arkitektur: x64   Storlek: 2 337 280 byte
PDUConstruct: 0x00000000 (OK)
Moduler: 11
  0x…  <modultyp>  <namn>  status=…
PDUDestruct: 0x00000000 (OK)
Ingen anslutning till bil har gjorts. Inga ComLogicalLinks skapades.
```

Exit-koder: `0` OK, `2` construct misslyckades, `3` layout mismatch, `4` DLL saknas/fel arkitektur.

### 5.5 Vad proben inte svarar på

Vilka ComParams/timings VW sätter, om VAS6154A accepterar en anslutning, eller vilka DIDs som
används. Det kräver senare steg med uttryckligt godkännande.

---

## 6. Felhantering

| Situation | Beteende |
| --- | --- |
| VCDS-katalogen saknas | `IsAvailable=false`, tydlig text med sökvägen, inga knappar aktiva |
| Fristående `.clb` | Listas inte (kan inte läsas); antalet redovisas i statusraden |
| Omdirigering mot `.clb` | Visas som "krypterad — kan inte läsas" |
| Artikelnummer hittas inte | Status: "Ingen label-fil matchar …" |
| Omdirigering går i cirkel | `Resolve` returnerar null; status förklarar |
| DLL saknas / fel bitness | Exit 4 med orsak |
| `PDUConstruct` felar | Exit 2 med statuskod i hex |

---

## 7. Test

- `VagCatalogViewModelTests` (temp-katalog): sökning på artikelnummer, chassibläddring,
  omdirigering visas, upplösning väljer rätt fil, saknad katalog, tom inmatning.
- `VagLabelLibraryResolveByPartNumberTests`: `8P0 907 279 C` löses upp till rätt fil
  **utan** chassihint (ren omdirigeringssökning), med chassihint, samt att okänt nummer ger null.
- `VagCatalogChassisTests`: chassi härleds ur `VehicleProfile.Model` ("A3 8P" → "8P"), okänt → tom.
- `MainViewModel`-test: nio sidor, `vag` finns.
- `DpduProbeOptionsTests`: argumenttolkning (`--modules`, `--dll`, `--help`, okänt argument).
- Befintliga 129 tester ska fortsätta vara gröna. Inga tester kräver VCDS-installation,
  DLL:en eller hårdvara.

---

## 8. Vad som lämnas till byggaren

- Exakt XAML-layout inom ramen för skissen.
- Textformuleringar på svenska i statusrader.
- Om `VagLabelEntry` blir en `record` eller liten klass.
- Hur `PDUGetResourceIds` hanteras senare (utanför denna design; kräver egen verifiering).

---

## 9. Beslut efter oberoende granskning

Granskaren hittade två oklarheter som skulle tvinga fram gissningar. De är avgjorda så här:

| Fråga | Beslut | Varför |
| --- | --- | --- |
| Räcker filnamnsmatchning för `8P0 907 279 C`? | **Nej.** Ny `ResolveByPartNumber` som även genomsöker alla `.lbl`-filers omdirigeringar, med chassi som valfri snabbväg | Numret finns bara inne i `8P-09.lbl`, inte som filnamn. Utan genomsökning skulle huvudscenariot i §1 inte fungera |
| Ska fristående `.clb` visas i listan? | **Nej.** Endast omdirigeringar mot `.clb` visas, med markeringen "krypterad" | `.clb` kan inte läsas utan VCDS; att lista dem som valbara vore att erbjuda tomma sidor. `VagLabelLibrary`s befintliga `.lbl`-semantik och test behålls |

Båda är byggarbeslut, inte kravändringar.

## 10. Källor

- `docs/VCDS-LABEL-DATA.md`
- `docs/PDUAPI-VW-D-PDU.md`
- `C:\Program Files\Softing\D-PDU API\11.32.002\PDUAPI_Demonstrator\pdu_api.h`
- `C:\Program Files\Softing\D-PDU API\11.32.002\PDUAPI_Demonstrator\pduapi_wrapper.h`
