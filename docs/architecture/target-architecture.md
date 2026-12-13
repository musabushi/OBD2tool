# Målarkitektur

**Föreslagen riktning.** Behåll en modulär Windowsapplikation med WPF, MVVM, DI och SQLite. Bryt upp efter ansvar i befintliga projekt först. Extrahera separata assemblyer när ett gränssnitt behöver egen versionering, processisolering eller oberoende testkörning.

```mermaid
flowchart TD
    UI[WPF arbetsytor] --> APP[Diagnostiska användarfall]
    APP --> POLICY[Kapabiliteter och åtgärdspolicy]
    APP --> VEH[Fordon och ECU-definitioner]
    POLICY --> SESSION[Sessionshanterare]
    SESSION --> PROT[Protokoll och korrelation]
    PROT --> ADAPT[Adapterkontrakt]
    ADAPT --> NATIVE[Native-värd eller adaptertransport]
    ADAPT --> SIM[Simulator och replay]
    APP --> STORE[(SQLite och sessionsunderlag)]
    STORE --> REPORT[Historik och PDF]
    STORE --> AI[AI på sanerat observationsunderlag]
    AI --> UI
```

| Ansvar | Ägare i övergången | Gräns |
|---|---|---|
| Begrepp och resultat | `AudiAI.Core` | Identitet, kapabilitet, observation, diagnosstatus och åtgärdsavsikt. |
| Diagnostiska användarfall | Nuvarande tjänster bakom applikationsfasader | Identifiera fordon, skanna, läsa OBD/UDS, pröva avbrott och spara resultat. |
| Definitioner | `AudiAI.Vehicle` och paketläsare | Variant, protokoll, adresseringsprofil, datadefinition och källversion. |
| Session, protokoll och adapter | `AudiAI.Communication` och befintliga native-värdar | Kontrakt vid payload-gräns respektive råramgräns. Ägarskap för kanal, operation och tidsbudget. |
| Presentation och lagring | `AudiAI.App`, `AudiAI.Storage`, `AudiAI.Reporting` | ViewModel använder användarfall och läsmodeller. PDF använder fryst sessionsunderlag. |
| Guidad felsökning | `AudiAI.AI` | Hypoteser och kontrollförslag utifrån sanerade observationer. Ingen adapterbehörighet. |

## En normal läsning

1. Ett användarfall väljer en explicit session och en versionerad ECU-definition. Policyn räknar tillgänglighet från adapter, öppen länk, protokoll, aktuell profil, identifierad ECU och tillstånd.
2. En operationsplan väljer en dokumenterad rutt. Protokollmodulen formar begäran och verifierar svarstjänst, ursprung, korrelation och innehåll. Native-returkoder och transportstatus följer resultatet.
3. En validerad observation sparas med operationens kontext. Rå data hanteras enligt lokal policy. UI, PDF och AI läser observationen med samma resultatstatus och tidsstämpel.
4. Byte av adapter, profil eller anslutning avslutar den gamla operationens stödrätt. En ny session har egen verifiering. Planerad och observerad topologi sparas var för sig.

## Invarianter

- En session har exakt en adapterinstans, kanal- eller länkstrategi och ägare. Samtidiga öppningar eller inkompatibla operationer kräver uttrycklig koordinering.
- Alla positiva och negativa svar behöver korrelation. `Timeout`, `Transportfel`, `Obekräftat svar`, `Negativt ECU-svar`, `Partiellt` och `Giltigt tomt` är urskiljbara. Visa alltid aktuell status och underlag för stöd.
- Aktiv scanning får bara använda profilbelagda adresser och godkända läsoperationer. Saknad profil kan ge manuell identifiering eller begränsad standard-OBD där förutsättningar finns.
- Skrivande eller aktiverande funktioner får egna användarfall och en separat sändpolicy. UI-kommandon innehåller ingen rå payload. AI fungerar genom data- och förklaringskontrakt utan operationsåtkomst. [Diagnostiksäkerhet](../knowledge-base/diagnostic-safety.md)

Se [migreringsstrategin](migration-strategy.md) för införande och återställning.
