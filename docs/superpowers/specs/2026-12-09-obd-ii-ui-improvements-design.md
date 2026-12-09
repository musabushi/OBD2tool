# Design: OBD-II UI-förbättringar (fler PIDs, bättre visning, spara mätvärden)

**Datum:** 2026-12-09  
**Projekt:** AUDI AI DIAGNOSTIC (fas 4)  
**Status:** Godkänt av användaren  

---

## 1. Intent och varför

Användaren vill läsa fler OBD-II PIDs från bilen, se mätvärden i en strukturerad tabell (inte bara rå hex), och spara mätvärden till fil för senare analys. Idag finns bara fyra knapp-kommandon i InterfacesView som visar rå hex-text. Det är svårt att tolka och spara ingenting.

## 2. Mål

| Mål | Kriterie |
|-----|----------|
| Fler Mode 01 PIDs | Minst 10 nya sensor-definitioner i ObdSensorCatalogue |
| Strukturerad mätningstabell | Ny vy med DataGrid som visar sensor, värde, enhet, tid |
| Spara mätvärden | Varje mätning skrivs till JSON-fil i %LOCALAPPDATA%\AudiAIDiagnostic\ |
| Endast läsning | Inga Mode 04, ECU-programmering eller komponentaktivering |

## 3. Icke-mål

- Ingen multi-frame ISO 15765-2 stöd ännu
- Ingen realtidsuppdatering (automatisk upprepning av läsning)
- Ingen SQLite-lagring (använder JSON-fil istället)

## 4. Arkitektur

```
AudiAI.App.ViewModels.ObdIIViewModel
   ├─ ObservableCollection<SensorReading> Measurements
   ├─ Commands: ReadPidCommand, ReadAllSupportedCommand, SaveMeasurementsCommand
   └─ SelectedSensor (från ObdSensorCatalogue)

AudiAI.App.Views.ObdIIView
   ├─ DataGrid: Measurements (Key, DisplayName, Value, Unit, RecordedUtc)
   ├─ Knappar per vald sensor från ObdSensorCatalogue
   └─ Status text

AudiAI.Vehicle.ObdII.ObdIIService (befintlig)
   └─ ReadPidAsync(SensorDefinition) → SensorReading
```

### Ansvarsfördelning

| Komponent | Ansvar |
|-----------|--------|
| ObdSensorCatalogue | Sensor-definitioner (nyckel, namn, enhet, PID, skala, offset) |
| ObdIIService | Hög nivå OBD-II-läsning via IOBDIIClient |
| ObdIIViewModel | UI-logik, mätningssamling, kommandon |
| ObdIIView | DataGrid, knappar, visning |

## 5. Filer att skapa/modifiera

### Skapa

| Fil | Ansvar |
|-----|--------|
| src/AudiAI.App/ViewModels/ObdIIViewModel.cs | VM med mätningssamling och kommandon |
| src/AudiAI.App/Views/ObdIIView.xaml | DataGrid + knappar |
| docs/superpowers/specs/2026-12-09-obd-ii-ui-improvements-design.md | Detta dokument |

### Modifiera

| Fil | Ändring |
|-----|---------|
| src/AudiAI.Vehicle/ObdSensorCatalogue.cs | Lägg till ~10 nya Mode 01 PIDs |
| src/AudiAI.App/App.xaml.cs | Registrera ObdIIViewModel i DI |
| src/AudiAI.App/MainViewModel.cs | Lägg till ObdII-sidan i navigation |

## 6. Nya PIDs att lägga till

| PID | Namn | Enhet | Skala | Offset |
|-----|------|-------|-------|--------|
| 0x24 | Luft/bränsle-förhållande | λ | 2/65536 | 0 |
| 0x26 | Bränsletryck | kPa | 3×0.79 | 0 |
| 0x29 | EGR-fel | % | 100/128 | -100 |
| 0x2F | Bränslenivå | % | 100/255 | 0 |
| 0x31 | Växellådans temperatur | °C | 1 | -40 |
| 0x5C | Drivaxelns hastighet | km/h | 1 | 0 |
| 0x46 | Ytterluftstemperatur | °C | 1 | -40 |
| 0x4B | Styrdonsspänning (alternativ) | V | 0.001 | 0 |

## 7. Säkerhet

- Endast läsning (inget Mode 04, ingen ECU-programmering)
- Alla mätvärden kommer från riktig läsning eller simulerad ECU i tester
- Inga påhittade data

## 8. Teststrategi

- Enhetstester för ObdSensorCatalogue (alla PIDs har giltiga värden)
- Enhetstester för ObdIIViewModel (läser via fake IOBDIIClient)
- Ingen test kräver riktig bil

## 9. Öppna frågor

- Ska mätvärden sparas per körning eller i en gemensam fil? (Rekommendation: gemensam JSON-fil med tidsstämpel)
- Ska mätvärden visas i realtid (upprepad läsning)? (Nej, initialt manuell läsning per knapp)
