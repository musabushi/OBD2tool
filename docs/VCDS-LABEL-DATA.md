# VCDS label-data — vad den innehåller och vad vi kan läsa

**Datum:** 2026-12-09
**Projekt:** AUDI AI DIAGNOSTIC
**Status:** Läsare implementerad i `AudiAI.Vehicle` (skrivskyddad). Ingen data kopieras in i repot.

---

## 1. Varför VCDS är en bra källa

VCDS (Ross-Tech) täcker hela VAG-koncernen: Volkswagen, Audi, Seat, Skoda, Bentley och
Lamborghini. Det är inte en bilmodellsspecifik källa — samma installation innehåller
mätblocksdefinitioner för hundratals chassin och artikelnummer.

Det som gör den användbar för oss är att en stor del av datat ligger i **okrypterade
textfiler** (`.lbl`) med ett enkelt, radbaserat format. Ingen dekompilering behövs.

| Filtyp | Antal (denna installation) | Kan läsas | Innehåll |
| --- | --- | --- | --- |
| `.lbl` | 1 189 | Ja | Mätblock, omdirigeringar, adaptationstexter |
| `.clb` | 1 818 | Nej (krypterad) | Samma innehåll, men krypterat |
| `.crd` | 48 | Nej (krypterad) | Kodningsbeskrivningar |
| `.xpl` | 3 | Delvis | Extra beskrivningar |

Av de 1 189 `.lbl`-filerna innehåller **467 egna mätblock** och **654 är
omdirigeringar** till andra filer (eller till krypterade `.clb`).

---

## 2. Filformatet

En label-fil är radbaserad text i Windows-1252/Latin-1:

```text
; kommentar
001,0,General
001,1,Engine Speed,(G28),Range: 0...6500 RPM\nSpecification (Idle): 620...750 RPM
001,2,Coolant,Temperature (G62),Range: -48.0...+143.0 °C
```

- Kolumn 1 = gruppnummer (1–255)
- Kolumn 2 = fältnummer, `0` är gruppens namn och `1–4` är mätfälten
- Kolumn 3–4 = rubrik och komponent, t.ex. `Coolant` + `Temperature (G62)`
- Kolumn 5 = område/specifikation som text
- `\n` i texten är en literal radbrytning

Chassifiler (t.ex. `8P-09.lbl`) är ofta **rena omdirigeringar**:

```text
REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279      ; 17 Byte (Basis)
REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C    ; 21 Byte (Highend)
```

Artikelnummerfältet kan innehålla flera kommaseparerade värden (`H,T,AA`) och
jokertecknet `?` (`02E-300-01?-???`). Målet kan vara en `.lbl` (läsbar) eller en
`.clb` (krypterad). En exakt indexbokstav måste vinna över ettbart artikelprefix —
annars väljs "Basis" i stället för "Highend".

---

## 3. Vad som är implementerat

| Klass | Ansvar |
| --- | --- |
| `VagLabelFileParser` | Tolkar mätblock och `REDIRECT`-rader, bryter ut komponentreferenser |
| `VagLabelLibrary` | Indexerar en lokal `Labels`-katalog, slår upp på artikelnummer/chassi, följer omdirigeringar |
| `VagMeasuringBlockGroup` / `VagMeasuringBlockField` | Datamodell för grupper och fält |
| `VagLabelRedirect` | Omdirigering med rangordnad matchning (exakt > prefix) |

Läsaren:

- läser **endast** från användarens egen VCDS-installation, skrivskyddat
- cachar filerna i minnet
- hoppar över krypterade `.clb`/`.crd` (kan inte avkodas utan VCDS)
- följer redirect-kedjor med skydd mot cykler
- kräver ingen VCDS-process och ingen hårdvara

Verifierat mot den riktiga installationen (`C:\Ross-Tech\VCDS\Labels`):
1 189 filer indexeras, BGU-motorn ger 71 grupper, och `8P0 907 279 C` löses upp
till rätt Highend-fil i stället för Basis.

---

## 4. Den viktiga begränsningen

Label-filerna beskriver **vilka fält som finns och vad de heter**, samt deras
textuella område. De innehåller **inte** byte-till-värde-formlerna. VCDS applicerar
sin egen skalning internt när den läser ett mätblock.

Det betyder:

| Fråga | Svar |
| --- | --- |
| Vilka mätblock finns för en ECU? | Ja, från `.lbl` |
| Vad heter fält 1–4 och vilket område anges? | Ja, från `.lbl` |
| Vilken byteordning/upplösning används? | **Nej**, inte från `.lbl` |
| Hur avkodas rådata till ett fysiskt värde? | **Nej** — kräver VCDS skalning eller empiri |

Detta är samma gräns som för ODX: beskrivningsdata ger struktur och metadata, men
själva avkodningen måste verifieras. Inga formler gissas in i `AudiAI.Core`.

---

## 5. Säkerhet och scope

- Endast läsning av filer på den egna datorn.
- Inga ändringar i VCDS-installationen, inga drivrutiner, ingen firmware.
- Ingen kodning, ingen adaptation, ingen aktivering — bara beskrivningsdata.
- Inget Ross-Tech-innehåll kopieras in i repot; filerna läses på plats.
- Krypterade filer lämnas orörda. Ingen kringgående av skydd.

---

## 6. Möjliga nästa steg

1. Koppla `VagLabelLibrary` till appens fordonsprofil: när en ECU:s artikelnummer
   är känt (från Mode 09 eller VCDS-utläsning) visas dess mätblock i gränssnittet.
2. Bygga en läs-only "mätblockskatalog" per chassi (Audi/Seat/Skoda/VW) i appen.
3. När skalning ska verifieras: gör det mot bil med kända värden, aldrig genom att
   gissa i koden.

---

## 7. Källor

- `C:\Ross-Tech\VCDS\Labels` (lokal installation, skrivskyddad)
- `docs/PDUAPI-VW-D-PDU.md` — VW:s D-PDU API och VAS 6154-vägen

---

## 8. I appen: sidan VAG-katalog

Appen har en ny sida, **VAG-katalog** (`VagCatalogViewModel` + `VagCatalogView`), som slår upp mätblock från den egna VCDS-installationen.

### Hur den används

- **Artikelnummersökning:** ange ett ECU-artikelnummer (t.ex. `8P0 907 279 C`, med eller utan mellanslag) och valfri motorkod (t.ex. `BGU`). Sökningen provar först direkt filnamnsmatchning, sedan chassit (snabbväg), och genomsöker annars alla indexerade omdirigeringar. Högsta matchstyrka vinner — en exakt indexbokstav slår ett artikelprefix.
- **Chassibläddring:** ange ett chassi (t.ex. `8P`) och bläddra i alla indexerade label-filer för det chassiet. Välj en fil för att se dess mätblock eller omdirigeringar.
- **Upplösning:** om den valda filen är en omdirigering, följ den med artikelnumret för att se målfilens mätblock.

### Vad som visas

- Gruppnummer, gruppnamn och fält 1–4 med komponentreferens och textuellt område — precis som i `.lbl`-filen.
- Omdirigeringar med mål-id och artikelnummer. Om målet är en krypterad `.clb` visas den med markeringen "krypterad — kan inte läsas" (ingen data kan visas för den).
- Statusrad med antal label-filer och antal krypterade `.clb` som inte listas.

### Sökväg

Katalogen auto-upptäcks som `C:\Ross-Tech\VCDS\Labels`. Sökvägen kan överstyras med nyckeln `VcdsLabelsPath` i `%LOCALAPPDATA%\AudiAIDiagnostic\settings.json`. Den visas på sidan Inställningar. Ingen mappväljare finns i UI:t.

### Begränsning

Sidan visar **definitioner**, inte avläst data. Ingen skalning eller byte-till-värde-formel finns i `.lbl`, så inga fysiska värden beräknas. Ingen hårdvara nås och ingen session öppnas från den här sidan.

