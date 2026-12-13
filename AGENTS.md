# Audi AI Diagnostic System

Windowsverktyg för läsande diagnostik av Audi, Volkswagen, Seat, Škoda, CUPRA och Volkswagen Commercial Vehicles. Appen startar **utan vald fordonsprofil**. Användaren identifierar fordonet automatiskt (via öppen diagnostiksession) eller väljer manuellt från katalogen. Audi A3 8P/BGU finns som test- och katalogprofil. Stöd i katalogen, simulatorsvar och verifierad fordonskommunikation har olika beviskrav.

## Kodkarta och standard

- `AudiAI.App` är .NET 10/WPF med CommunityToolkit.Mvvm. `App.xaml.cs` konfigurerar DI och `App.xaml` mappar vyer. Kontrollera båda vid navigeringsändringar.
- `AudiAI.Core` äger modeller och kontrakt. `AudiAI.Vehicle` äger profiler, kataloger och etiketter. `AudiAI.Communication` äger upptäckt, sessioner, OBD/UDS, VAS, J2534, bridge och simulator.
- `AudiAI.J2534Host` är appens x86-värd. `AudiAI.Bridge32` används för probe och simulator. `AudiAI.Storage` äger SQLite och EF Core, `AudiAI.Reporting` PDF och `AudiAI.AI` analys av insamlade resultat.
- Följ `.editorconfig`, `Directory.Build.props` och `global.json`. Behåll nullable, varningar som fel och etablerade namngivnings- och formateringsmönster. Återanvänd kontrakt, använd tydliga typer vid protokollgränser och håll ändringen nära den ansvariga komponenten. Vyer visar tillstånd och kommandon. Protokolltolkning, datalagring och native-anrop hör hemma i respektive tjänst.
- Bevara kompatibilitet för befintliga anropare och data. Skilj transportfel, timeout, cancellation, negativt ECU-svar, felaktig data och giltigt tomt resultat. Öppning, stängning och återförsök ska ha definierat ägarskap och lämna konsekvent tillstånd.

## Fordon och protokoll

- Upprätthåll projektets läsomfattning vid gränsen som faktiskt sänder trafik, inklusive bridge-värden. Fordonskommunikation, adapterprov, trafikfångst och bench-test kräver uttryckligt tillstånd för det konkreta provet. Ordinarie utveckling och tester använder simulator eller testdubblar. Ändringar av drivrutiner, Windows-policy och firmware ligger utanför normal utveckling. Se [diagnostiksäkerhet](docs/knowledge-base/diagnostic-safety.md).
- Kräv källa för varje ECU-adress, DID, PID, protokollparameter, tolkning och tillverkarspecifik tjänst. Knyt fordonsuppgifter till profil, ECU och relevant version. Verifiera avsändare, riktad tjänst, svarslängd och identitetsfält innan ett värde rapporteras. Se [ECU-adressering](docs/knowledge-base/ecu-addressing.md).
- Håll D-PDU-resurs, CLL, CoP och svarskorrelation isär. Kontrollera leverantörs-ABI och MDF för vald DLL. På J2534 ska ramtolkningen motsvara kanalens API-kontrakt och testas i den värd som appen verkligen startar. Välj transportskill vid ändringar i respektive lager.

## Verifiering

- Ändrad parser, adressering, timeout, filter eller native-gräns kräver riktade regressionskontroller när befintliga tester inte fångar felet. Använd källförankrade testvektorer och negativa fall. Kör relevant xUnit-projekt och Release-bygg med `AudiAIDiagnostic.sln` vid kodändringar.
- Isolera testernas skrivvägar från appens ordinarie data och loggar. Auto-Scan-tester ska använda en separat temporär rapportkatalog. Kontrollera testens förutsättningar före körning. Redovisa vad som faktiskt kördes och vad som hoppades över. Se [verifieringsnivåer](docs/knowledge-base/hardware-validation.md) och [kända problem](docs/knowledge-base/known-issues.md).

## Git och arbetskontext

- Kontrollera Git-status före och efter ändring. Respektera befintliga lokala ändringar. Commit, push och andra delade Git-åtgärder kräver användarens uppdrag. Skapa arbetsgren vid behov med prefix `codex/`. Lägg aldrig till hemligheter, VIN, serienummer, fångad trafik, leverantörsbinärer eller lokala loggar i Git.
- Använd `rtk` enligt användarens RTK-instruktion. Sök riktat med `rg` och läs aktuella anrop, runtomliggande kod och närliggande tester. Läs [kunskapsbasens index](docs/knowledge-base/README.md) för att välja nästa källa. Ladda endast färdigheter och referenser som påverkar uppgiften. Sammanfatta verifierade fynd med källhänvisningar i stället för att återge fullständiga loggar eller manualer.
- Referenser utanför repot är miljöberoende. Dokumentera version och bevisnivå. MCP är valfritt stöd för arbetet. Se [MCP-inventeringen](docs/knowledge-base/mcp.md).
