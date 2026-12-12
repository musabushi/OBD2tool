# Readiness/Emissions + DTC Descriptions – Design Document

**Datum:** 2026-12-12
**Status:** Godkänd

## Intent & Varför
- **Fas 2 (Readiness/Emissions):** Visa OBD-II readiness monitors (PID 0x01), MIL-status, DTC-count för emissionsprov.
- **Fas 3 (DTC-beskrivningar):** Svensk text för P-koder (t.ex. "P0171: System för fattig/rik på bank 1") i Diagnostik, OBD-II och Auto-Scan.

## Mål

### Fas 2: Readiness/Emissions
- Ny flik "Readiness" i OBD-II-vyn (eller separat flik)
- Läs Mode 01 PID 0x01 (readiness bitmap 4 bytes = 32 monitors)
- Visa per monitor: namn, status (Tested / Not Tested / Not Supported)
- Visa MIL-status (tänd/släckt) + DTC-count från Mode 01 PID 0x01 / Mode 09 PID 0x01
- Knapp "Läs Readiness" – read-only, serialiserad via LiveDataService

### Fas 3: DTC-beskrivningar (SV)
- Inbyggd databas ~200 vanligaste P-koder med svensk text
- Lookup-funktion `DtcCatalogue.Lookup(code) → string`
- Integreras i:
  - Diagnostik-flik (DTC-lista visar beskrivning)
  - OBD-II-flik (Mode 03/07 lista visar beskrivning)
  - Auto-Scan-rapport (beskrivning per DTC)
- Fallback: "Okänd felkod" om kod saknas

## Icke-mål
- Ingen programmering/clear DTC (endast läsning)
- Ingen extern databas – all data inbyggd
- Ej UDS readiness (0x19 0x0A) – bara OBD-II Mode 01/09

## Begränsningar
- Read-only (inga Mode 04/clear)
- Serialiserade förfrågningar via LiveDataService
- Svenska texter (sv-SE)
- TreatWarningsAsErrors=true → 0 varningar Release

## Tillvägagångssätt

| Komponent | Tillvägagång |
|-----------|-------------|
| **Readiness** | Nya `ReadinessMonitor` modell + `ReadinessService` + `ReadinessViewModel` + `ReadinessView` (ny flik i OBD-II eller separat) |
| **DTC-katalog** | `DtcCatalogue.cs` med `Dictionary<string, string>` inbyggd + `DtcCatalogue.Lookup(code)` |
| **UI** | Ny flik "Readiness" i ObdIIView (eller separat flik i sidebar) + DTC-listor visar beskrivning |

## Design (kort)

### Modeller
```csharp
// Core/Models/ReadinessModels.cs
public readonly record struct ReadinessMonitor(string Name, bool Supported, bool Tested);
public readonly record struct ReadinessResult(IReadOnlyList<ReadinessMonitor> Monitors, bool MilOn, int DtcCount);

// Core/Models/DtcCatalogue.cs
public static class DtcCatalogue {
    public static string Lookup(string code) => _map.TryGetValue(code, out var desc) ? desc : "Okänd felkod";
    private static readonly Dictionary<string, string> _map = new() { {"P0171", "System för fattig/rik på bank 1"}, ... };
}
```

### Tjänster
- `ReadinessService` – läser PID 0x01 (4 bytes readiness + MIL + DTC-count), bygger `ReadinessResult`
- `DtcCatalogue` – statisk lookup, inget DI behövs

### ViewModels
- `ReadinessViewModel` – `ReadinessAsync()`, visar lista med monitor-namn + status
- Existerande `ObdIIViewModel` / `DiagnosticsViewModel` / `AutoScanViewModel` anropar `DtcCatalogue.Lookup()` för visning

### UI
- Ny flik "Readiness" i ObdIIView.xaml (DataGrid: Monitor, Stöds, Testad)
- DTC-listor (ObdIIView, DiagnosticsView, AutoScan) visar kod + beskrivning

## Filer som skapas/ändras

**Nya:**
- `src/AudiAI.Core/Models/ReadinessModels.cs`
- `src/AudiAI.Core/Models/DtcCatalogue.cs`
- `src/AudiAI.Communication/ObdII/ReadinessService.cs`
- `src/AudiAI.App/ViewModels/ReadinessViewModel.cs`
- `src/AudiAI.App/Views/ReadinessView.xaml`
- `src/AudiAI.App/Views/ReadinessView.xaml.cs`
- `tests/AudiAI.Tests/Models/ReadinessModelsTests.cs`
- `tests/AudiAI.Tests/Models/DtcCatalogueTests.cs`
- `tests/AudiAI.Tests/ObdII/ReadinessServiceTests.cs`
- `tests/AudiAI.Tests/ViewModels/ReadinessViewModelTests.cs`

**Ändrade:**
- `src/AudiAI.App/App.xaml.cs` (DI: ReadinessService, ReadinessViewModel, ReadinessView)
- `src/AudiAI.App/ViewModels/ObdIIViewModel.cs` (DtcCatalogue lookup i DTC-lista)
- `src/AudiAI.App/ViewModels/DiagnosticsViewModel.cs` (DtcCatalogue lookup)
- `src/AudiAI.App/ViewModels/AutoScanViewModel.cs` (DtcCatalogue lookup i rapport)
- `src/AudiAI.App/Views/ObdIIView.xaml` (ny flik Readiness)
- `src/AudiAI.App/Views/ObdIIView.xaml.cs` (ReadinessView embedded)
- `src/AudiAI.App/Views/DiagnosticsView.xaml` (visa beskrivning)
- `src/AudiAI.App/Views/AutoScanView.xaml` (visa beskrivning i rapport)
- `src/AudiAI.App/App.xaml.cs` (DI registration)
- `tests/AudiAI.Tests/ObdII/ReadinessServiceTests.cs` (stubbar)

## Nästa steg
1. Skriv plan (invoke `writing-plans`)
2. TDD: Modeller → Service → ViewModel → View → Integration
3. Bygg, test, verifiera