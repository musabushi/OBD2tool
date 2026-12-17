# Teknisk utvecklingsplan

**Föreslagen ordning för beslut.** Detta är ett planeringsunderlag. Fas 1A är genomförd i kod och API-dubblar. Separat auktorisation behövs för fysisk körning och större implementation.

| Fas | Avgränsad leverans | Beroenden | Godkännandekriterier |
|---|---|---|---|
| T0. Beslut och baslinje | Välj läsrelease, stöddefinitioner och arbetsform. Bevara Fas 1A som separat granskningsbar förändring. | Inga | Ägaren godkänner plan och avgränsning. Etablera reproducerbar testbaslinje där Auto Scan skriver isolerat. Registrera vilka äldre fall som faktiskt exekveras. |
| T1. VAS-bevis och sessionskvalitet | Godkänd läsande USB-verifiering samt smal sessionsmodell som återanvänder Fas 1A. | T0. Fysisk del kräver särskilt tillstånd. | Rätt VAS-modul, CLL, accepterad URID-tabell, matchande svar och städning. Data från en annan ECU eller avvisad adress får aldrig ge lyckad operation. Fysisk del rapporterar exakt vilka steg som passerar. |
| T2. Adapterkontrakt och J2534 | Avgränsad kontraktsspärr, rätt ISO15765-inramning, paketerad 32/64-bitarsstrategi och kapabilitetsutvärdering. | T0 för offline, T1:s kontrakt för slutlig integration. | Legacy- och ny läsväg kan jämföras offline. Verkliga native-gränsen provas med passande dubbel. Fel filter och otillåten payload ger inget positivt stöd eller native-sändning. MongoosePro och andra J2534-produkter kvalificeras var för sig. |
| T3. Fordonsidentitet och topologi | Säkra definitionspaket, kandidatresolver, ECU-topologi, profilbelagd adressering. | T0. T1/T2 krävs för verifierade fysiska profiler. | Prova flera oberoende profiler, inkluderat olika generationer och mer än ett märke i testdata. Saknad eller tvetydig data ger partiell identitet. Paketen kan migreras och rullas tillbaka. |
| T4. Läsande funktioner | Auto Scan, DTC, OBD/EOBD, ECU ID, Freeze Frame och Live Data som separata vertikala leveranser. Advanced Measuring Values efter verifierade data. | T3 samt kvalificerad transport per leverans. | Negativa och partiella fall passerar. Auto Scan har olika utfall för nåbar ECU, misslyckad läsning och verifierat tom felminne. Varje mätvärde har definition, källstatus och tidsstämpel. |
| T5. Desktop och produktidentitet | WPF-designsystem, två teman, sv/en, topologi, grafer, anslutnings- och spänningsstatus, AI-panel. | T0 för design- och navigeringsdel, T3/T4 för livekoppling. | Beslutad identitet, visuellt särskild från referensprodukter. Appens kärnresor och samtliga vyer verifierade på föreslagna storlekar, DPI och teman. |
| T6. Historik, PDF och AI | Versionerade sessionsunderlag, export och guidad lokal analys med valfri extern förfining. | T3 för metadata, T4 för observationer. | Historik och PDF stämmer med sparad dataversion. Proveniens syns i AI-underlag. Offlineflödet fungerar utan leverantör. Externa anrop testas med sanerat underlag och testdubbel. |
| T7. Protokoll- och adapterbredd | Utvärdera K-Line/ISO 9141-2, KWP1281/KWP2000, TP 1.6/2.0, DoIP, CAN FD samt ytterligare VCI. Leverera en kombination i taget. | T2/T3 samt kvalificerade källor och provobjekt per del. | Varje kombination har oberoende källvektorer, testresultat för felvägar och reproducerbart fysiskt prov innan stöd publiceras. |
| T8. Auktoriserade verkstadsåtgärder | Separata beslut för Coding, Adaptation, Basic Settings, Output Tests, servicefunktioner, eventuell DTC-rensning och legitim SFD. | Stabil läsrelease, dokumenterade åtgärdsprofiler, verifierad policy och ägarens godkännande av varje fysisk provomfattning. | Dubbelgrind i applikation och sändvärd, kontrollerat mål och åtgärd, frånkopplings- och felprov, loggning och verifierad efterkontroll. SFD kräver godkänd officiell åtkomstväg och aktuell behörighet. |

---

## Milestone: v0.1.0-dev — Unified Development Baseline (2025-12-17)

**Status:** ✅ **COMPLETE** — Integrated into Master at commit `85103ef`, tagged `v0.1.0-dev`

### Integrated Checkpoints
| Checkpoint | Commit | Description |
|---|---|---|
| Diagnostics | `831a7d8` | Transport-level OBD-II qualification, HW04-HW12 scenario isolation, HW04/HW10 bitmap-only, session/responder isolation |
| Application | `b1a127e` | Motorsport GUI, telemetry visualization, dark/light themes, universal VAG vehicle selection, ECU topology |
| Research | `1af7a5d` | Validated knowledge base (already integrated in Diagnostics at `27506ce`) |

### Delivered Capabilities
- **Transport-level authorization** at native send boundaries (`ObdRequestBoundary`, `ObdQualificationPolicy`)
- **HW04–HW12 scenario isolation** with bitmap discovery for HW04/HW10
- **Session and responder isolation** via `DiagnosticSessionManager`
- **VAS 6154 TP2.0 identification & teardown** (`Vas6154Tp20Session`)
- **J2534 x86 host** (self-contained single-file, 95.7 MB) at `artifacts/j2534host/`
- **Motorsport GUI** — RPM/Coolant/Voltage gauges, theme-aware graphs, provenance-styled telemetry
- **Universal VAG vehicle selection** — 6 profiles (Audi A3 8P BGU/BSE, etc.)
- **Offline VAG measuring block decoder** (MIT-licensed, 403 lines, reusable)
- **All 11 engineering skills** preserved in `.agents/skills/`
- **Knowledge base** integrated in `docs/knowledge-base/` and `docs/research/`

### Verification Results
| Check | Result |
|---|---|
| Release Build | ✅ 0 warnings, 0 errors (14 projects) |
| Unit Tests | ✅ 844/844 pass |
| x86 Host Tests | ✅ 8/8 pass (simulator + offline) |
| Hardware Scripts | ✅ 14/14 syntactically valid |
| Git Whitespace | ✅ Clean |
| Gitleaks (integration range) | ✅ No leaks found |

### Launcher
- **PowerShell:** `Launch-DiagCoreAI.ps1` — Full-featured with auto-build, validation, env var setup
- **Batch:** `Launch-DiagCoreAI.bat` — Delegates to PowerShell launcher
- **Desktop Shortcut:** `DiagCore AI.lnk` created on user's Desktop

### Remaining Work
- T1: Physical VAS 6154 USB validation (requires hardware access authorization)
- T2: Physical J2534 adapter qualification (requires MongoosePro/other adapter testing)
- T3: Additional vehicle profiles beyond Audi A3 8P
- T4: Vertical feature delivery (Auto Scan, DTC, Live Data, etc.)
- T5: Product identity finalization
- T6–T8: History/AI, protocol breadth, workshop operations

**Aktuellt läge.** T0–T5 baslinje är **grön** för offline/simulator. T1 genomförs som egen leverans när testfordon och adapter är tillgängliga och USB-provets läsomfattning är klar. Om URID eller svarsidentitet fallerar i fysisk körning stannar stödstatus vid den senaste belagda nivån. [T0-baslinje](t0-baseline.md) · [VAS-provet](../knowledge-base/vas6154-hardware-test-plan.md) · [Teststrategi](../architecture/testing-validation-strategy.md)

T2 har verifierat två delar med testdubblar. Bridge avvisar otillåtna nyttolaster före pass-thru-anropet. J2534:s normala 11-bitars ISO15765-väg använder rätt nyttolastformat och kontrollerar exakt svarskälla. Verifiering av den paketerade värden och kvalificering av fysisk adapter återstår. [Diagnostiksäkerhet](../knowledge-base/diagnostic-safety.md) · [J2534-referens](../knowledge-base/j2534-reference.md)

## Arbetsform och Codex-kvot

1. Börja med Git-status, `AGENTS.md`, fasraden och ett relevant arkitekturdokument. Läs därefter bara anropets normala kodväg och närmaste testfall. Reservera full inventering för en faktiskt ändrad gräns eller en ny releasebaslinje.
2. En ändring eller leveransnota per vertikal del. Ange mål, icke-mål, behörighet, filer, kunskapskällor och erforderlig testnivå. Använd `rtk` och riktade `rg`-lägen. Sök i befintlig kunskapsbas innan referenser hämtas igen.
3. Kör smala testfilter först. Bredda till lösningsbygg och relevanta korsningsprov vid fasgrind. Spara byggstatus och sanerad evidens på en kort plats med entydiga länkar, utan att duplicera fulla loggar eller leverantörshandböcker.
4. Vid avslut, uppdatera ändrade antaganden, stödmatrixposter och nästa blockerare i aktuellt dokument. Återanvänd verifierat underlag mellan uppgifter. Använd Git för granskning och lägesjämförelse. Delade Git-åtgärder följer projektets uttryckliga godkännanden.
5. Ägarbeslut hålls separata för varumärke, produktionsmigrering, fysisk testomfattning och framtida skrivfunktioner. Förändrad eller okänd risk stoppar det berörda provet och dokumenteras i fasnoten.
