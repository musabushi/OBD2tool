# Auto-Scan – Design Document

**Datum:** 2026-12-12
**Status:** Godkänd

## Intent & Varför
Användaren vill kunna köra en fullständig Auto-Scan (som VCDS) som skannar alla 22 kända ECU:er i A3 8P, läser VIN + DTC:er per ECU, och genererar en textrapport i VCDS AutoScan.txt-format som sparas automatiskt.

## Mål
- Ny flik "Auto-Scan" i sidomenyn (mellan OBD-II och LiveData)
- Knapp "Starta Auto-Scan" som kör sekventiell skanning av alla 22 ECU:er
- Per ECU: läs VIN (UDS 0x22 F190) + DTC:er (UDS 0x19 0x02, mask 0xFF)
- Timeout 3 sekunder per ECU
- Progress bar + status text under körning
- Resultat-tabell: ECU, Namn, CAN-ID, VIN, DTC-antal, Status (OK/FEL/Ingen svar)
- Automatisk sparande av rapport i AutoScan_YYYYMMDD_HHMMSS.txt i loggmapp
- Read-only – ingen skrivning till bilen

## Icke-mål
- Ingen programmering/kodning/anpassning
- Ingen säkerhetsåtkomst (SecurityAccess)
- Ingen batterianpassning
- Ingen parallell scanning (seriell för att inte överbelasta bussen)

## Begränsningar
- Kräver öppen VAS 6154-session (DiagnosticSessionManager)
- Använder befintliga UdsService.ReadVinUdsAsync + ReadDtcsUdsAsync
- Serialiserade förfrågningar via LiveDataService gate
- Svenska UI-texter

## Tillvägagångssätt (valda)
**Alternativ A: Ny flik "Auto-Scan"** – godkänt av användare.

Andra alternativ som avvisades:
- B: Knapp i Diagnostik-flik (blir klumpigt)
- C: Bakgrundstjänst (överkurs, användaren vill se resultat direkt)

## Design (kort)

### UI
- AutoScanView.xaml + AutoScanViewModel.cs (MVVM, CommunityToolkit.Mvvm)
- Sidomeny: flik mellan OBD-II och LiveData
- Innehåll: 
  - Header: "Auto-Scan – A3 8P"
  - Knapp: "Starta Auto-Scan" (disabled vid ingen session / pågående skanning)
  - ProgressBar (0–22) + StatusText "Skannar 03 – Bromsar/ABS..."
  - DataGrid/Lista med kolumner: Adr, Namn, CAN-ID, VIN, DTC, Status
  - Nere: "Rapport sparad: <filnamn>" (efter avslut)

### Logik (AutoScanService.cs)
- Konstruktor: UdsService, IDiagnosticSessionManager, ILogger
- Metod: Task<AutoScanResult> RunAsync(CancellationToken)
- Loopar UdsCatalogue.Ecus i ordning
- Per ECU:
  1. wait _uds.ReadVinUdsAsync(canId) → vinText (eller "–")
  2. wait _uds.ReadDtcsUdsAsync(0xFF, canId) → dtcCount (eller 0)
  3. Bestäm status: OK (vin + dtc=0), FEL (dtc>0), Ingen svar (timeout/fel)
  4. Uppdatera progress + UI via callback/PropertyChanged
- Bygg rapporttext (VCDS-format)
- Spara till C:\Users\<user>\AppData\Local\AudiAIDiagnostic\logs\AutoScan_YYYYMMDD_HHMMSS.txt
- Returnera AutoScanResult med lista + filväg

### Modeller
- AutoScanEcuResult: CanId, Name, Vin, DtcCount, Status (enum: Ok, Fault, NoResponse, Skipped)
- AutoScanResult: List<AutoScanEcuResult>, ReportPath, StartedAt, CompletedAt

### Teststrategi (TDD)
1. AutoScanServiceTests – stubba UdsService med fasta svar per ECU, verifiera:
   - Korrekt antal anrop (22 × VIN + 22 × DTC)
   - Resultatlista matchar stubbade data
   - Rapporttext genereras korrekt
   - Fil sparas (mockat FileSystem)
2. AutoScanViewModelTests – verifiera:
   - Knapp disabled utan session
   - Progress uppdateras
   - Resultat visar rätt status
3. Integration: AutoScanView renderas i app (manuell smoke-test)

## Filer som skapas/ändras
**Nya:**
- src/AudiAI.Core/Models/AutoScanModels.cs (modeller)
- src/AudiAI.Communication/Uds/AutoScanService.cs (logik)
- src/AudiAI.App/ViewModels/AutoScanViewModel.cs (VM)
- src/AudiAI.App/Views/AutoScanView.xaml (vy)
- src/AudiAI.App/Views/AutoScanView.xaml.cs (code-behind)
- 	ests/AudiAI.Tests/Uds/AutoScanServiceTests.cs
- 	ests/AudiAI.Tests/ViewModels/AutoScanViewModelTests.cs
- docs/superpowers/specs/2026-12-12-autoscan-design.md (detta)

**Ändrade:**
- src/AudiAI.App/App.xaml.cs – registrera AutoScanService + AutoScanViewModel i DI
- src/AudiAI.App/Views/MainWindow.xaml – lägg till flik i sidomeny
- src/AudiAI.App/Resources/Strings/Strings.resx – svenska texter

## Nästa steg
1. Skriv plan (invoke writing-plans)
2. TDD: röda tester → gröna implementation
3. Bygg, test, verifiera mot VAS 6154
