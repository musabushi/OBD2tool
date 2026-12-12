# Freeze Frame (Mode 02) + ECU Identification (UDS 0x22 F190-F199) – Design Document

**Datum:** 2026-12-12
**Status:** Godkänd

## Intent & Varför
- **Fas 1 (Freeze Frame):** Läs Mode 02 PID-data som fångades när en DTC satte (snapshot av RPM, load, temp, etc. vid felet). Väsentligt för att förstå vad som hände vid felet.
- **Fas 2 (ECU-identifikation):** Läs UDS 0x22 data identifiers F190-F199 (VIN, tillverkare, systemnamn, leverantör, HW/SW-versioner, serienummer, datum) för att identifiera vilken ECU man pratar med.

## Mål

### Fas 1: Freeze Frame (Mode 02)
- Ny flik "Freeze Frame" i OBD-II-vyn (eller separat flik)
- Läs Mode 02 PID-data för varje DTC (använder DTC-index från Mode 03/07)
- Visa PID-värden som fångades vid DTC-triggar: RPM, motorlast, kylvattenstemp, insugsluftstemp, gasspjällsläge, MAP, bränsletrim, etc.
- Använder befintlig `LiveDataService` / `ObdIIProtocol` för avkodning
- Read-only, serialiserade förfrågningar

### Fas 2: ECU-identifikation (UDS 0x22 F190-F199)
- Läs standard DIDs F190-F199 per vald ECU (från Diagnostik-flikens ECU-väljare)
- DIDs: F190=VIN, F191=Tillverkare, F192=ECU SW version, F193=Systemnamn, F194=Systemleverantör, F195=ECU HW version, F196=ECU SW version (detaljerad), F197=ECU serienummer, F198=ECU SW datum, F199=ECU HW datum
- Visa i Diagnostik-flik (ny "ECU Info" sektion) och/eller Auto-Scan rapport
- Read-only, serialiserade förfrågningar

## Icke-mål
- Ingen programmering/clear DTC
- Ingen extern databas – all avkodning inbyggd
- Ej Mode 06/07/09 utökade (separata faser)

## Begränsningar
- Read-only (inga Mode 04/clear)
- Serialiserade förfrågningar via LiveDataService
- Svenska texter (sv-SE)
- TreatWarningsAsErrors=true → 0 varningar Release

## Tillvägagångssätt

| Komponent | Tillvägagång |
|-----------|-------------|
| **Freeze Frame** | Nya `FreezeFrameService` läser Mode 02 PID-data per DTC-index. Integrerad i OBD-II-flik (ny sub-tab "Freeze Frame"). Använder befintlig `ObdIIProtocol.DecodeSensorValue` för avkodning. |
| **ECU ID** | Utsöker befintlig `UdsService.ReadDataByIdentifier` (0x22) för DIDs F190-F199. Visa i Diagnostik-flik (ny "ECU Info" panel) + Auto-Scan rapport. |

## Design (kort)

### Modeller
```csharp
// Core/Models/FreezeFrameModels.cs
public readonly record struct FreezeFrameData(
    string DtcCode,
    IReadOnlyList<SensorReading> PidValues);  // PID + decoded value + unit

// Core/Models/EcuIdentificationModels.cs
public readonly record struct EcuIdentification(
    string Vin,
    string Manufacturer,
    string EcuSwVersion,
    string SystemName,
    string SystemSupplier,
    string EcuHwVersion,
    string EcuSwVersionDetailed,
    string EcuSerial,
    string EcuSwDate,
    string EcuHwDate);
```

### Tjänster
- `FreezeFrameService` – läser Mode 02 för given DTC (index från Mode 03/07 lista). Använder `IOBDIIClient` + `ObdIIProtocol`.
- `EcuIdentificationService` – läser DIDs F190-F199 via `UdsService` (0x22). Returnerar `EcuIdentification`.

### ViewModels
- `FreezeFrameViewModel` – välj DTC från lista → "Läs Freeze Frame" → visa tabell med PID-värden
- `EcuIdentificationViewModel` – i Diagnostik-flik, läs ECU-info för vald ECU

### UI
- OBD-II-flik: ny sub-tab "Freeze Frame" (DataGrid: PID, Värde, Enhet, Beskrivning)
- Diagnostik-flik: ny "ECU Info" panel under DTC-lista
- Auto-Scan rapport: inkludera ECU-identifikation per ECU

## Filer som skapas/ändras

**Nya:**
- `src/AudiAI.Core/Models/FreezeFrameModels.cs`
- `src/AudiAI.Core/Models/EcuIdentificationModels.cs`
- `src/AudiAI.Communication/ObdII/FreezeFrameService.cs`
- `src/AudiAI.Communication/Uds/EcuIdentificationService.cs`
- `src/AudiAI.App/ViewModels/FreezeFrameViewModel.cs`
- `src/AudiAI.App/ViewModels/EcuIdentificationViewModel.cs`
- `src/AudiAI.App/Views/FreezeFrameView.xaml`
- `src/AudiAI.App/Views/EcuIdentificationView.xaml`
- `tests/AudiAI.Tests/Models/FreezeFrameModelsTests.cs`
- `tests/AudiAI.Tests/Models/EcuIdentificationModelsTests.cs`
- `tests/AudiAI.Tests/ObdII/FreezeFrameServiceTests.cs`
- `tests/AudiAI.Tests/Uds/EcuIdentificationServiceTests.cs`
- `tests/AudiAI.Tests/ViewModels/FreezeFrameViewModelTests.cs`
- `tests/AudiAI.Tests/ViewModels/EcuIdentificationViewModelTests.cs`

**Ändrade:**
- `src/AudiAI.App/App.xaml.cs` (DI: FreezeFrameService, EcuIdentificationService, ViewModels, Views)
- `src/AudiAI.App/ViewModels/ObdIIViewModel.cs` (Freeze Frame sub-tab)
- `src/AudiAI.App/ViewModels/DiagnosticsViewModel.cs` (ECU Info panel)
- `src/AudiAI.App/ViewModels/AutoScanViewModel.cs` (ECU ID i rapport)
- `src/AudiAI.App/Views/ObdIIView.xaml` (Freeze Frame sub-tab)
- `src/AudiAI.App/Views/DiagnosticsView.xaml` (ECU Info panel)
- `src/AudiAI.App/Views/AutoScanView.xaml` (ECU ID i rapport)
- `src/AudiAI.App/App.xaml.cs` (DI registration)
- `tests/...` (test updates)

## Nästa steg
1. Skriv plan (invoke `writing-plans`)
2. TDD: Modeller → Service → ViewModel → View → Integration
3. Bygg, test, verifiera