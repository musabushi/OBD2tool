# Kända problem

Baslinje från inventeringen vid `51e8aaa`. Följ källan och kontrollera aktuell kod innan ett fynd återanvänds. Ändra ett fynd till avhjälpt först när en regressionskontroll eller tydlig verifiering finns.

| Prio | Fynd | Kontroll vid åtgärd |
|---|---|---|
| P0 | **Åtgärdad i kod och regressionstest.** J2534 ISO15765 använder drivrutinens nyttolastformat och ett exakt filter per fysiskt CAN-adresspar. [Inramning](../../src/AudiAI.Communication/J2534/J2534NativeApi.cs) · [Tester](../../tests/AudiAI.Tests/J2534/J2534NativeApiTests.cs) | Verifiera TX, RX och återsammansatta flerramssvar med publicerad x86-värd och fysisk adapter. |
| P0 | **Fysiskt verifierad URID-konfiguration i VAS D-PDU.** [Första USB-provet](vas6154-usb-validation-2026-12-13.md) gav `0x103/0x133`. [VW:s OBD-profil](vas6154-obd-profile-2026-12-13.md) nådde COMM_STARTED och gav `0x104/0x131` vid omläsning. | Jämför sändningsindikering och svar med en godkänd referensläsning. Verifierat ECU-svar saknas. |
| P0 | **Åtgärdad i kod och regressionstest.** Bridge tillämpar läspolicyn före drivrutinsanropet. [BridgeServer](../../src/AudiAI.Communication/Bridge/BridgeServer.cs) | Behåll testkravet på noll drivrutinsanrop för avvisade begäranden. |
| P0 | **Åtgärdad i UI-1.** Auto Scan, Readiness, Freeze Frame och ECU Identifiering har WPF-mallar och uppdaterade stilreferenser. [WPF-resurser](../../src/AudiAI.App/App.xaml) | Bevara den körbara kontrollen av navigation och konkret vytyp. [WPF-test](../../tests/AudiAI.Tests/ViewXamlTests.cs) |
| P0 | **Verifierad i kod.** Freeze Frame tolkar syntetisk svarslayout och kan visa `DTC_Index_*`. ECU ID har avvikande DID-etiketter. [Freeze Frame](../../src/AudiAI.Communication/ObdII/FreezeFrameService.cs) · [ECU ID](../../src/AudiAI.Communication/Uds/EcuIdentificationService.cs) | Testa standardenligt bildrutenummer, utlösande DTC och korrekt benämning per DID. |
| P0 | **Verifierad i kod.** Auto-Scan kräver hårdkodat VAS-id och kan visa friskstatus vid misslyckad DTC-läsning. [Auto-Scan](../../src/AudiAI.Communication/Uds/AutoScanService.cs) | Kontrollera aktiv J2534-session och partiella svar i båda riktningar. |
| P1 | **Testskrivvägen isolerad i T0.** Hela huvudsviten kördes utan ändringar i appens Auto-Scan-rapporter. Ordinarie rapportnamn har sekundupplösning. [T0-baslinje](../product/t0-baseline.md) | Verifiera och åtgärda kollisionsrisk vid samtidiga rapporter. |
| P1 | **Delvis åtgärdad.** J2534 försöker stänga kanalen vid fel i standardfiltret, återförsöker nekade riktade filter och begränsar upprepade läsningar till en gemensam tidsbudget. Sessionshanteraren kan släppa igenom samtidiga öppningar. [J2534](../../src/AudiAI.Communication/J2534/J2534NativeApi.cs) · [Sessionshantering](../../src/AudiAI.Communication/Sessions/DiagnosticSessionManager.cs) | Prova avbrott och parallella anslutningsförsök i sessionshanteringen. |

**Verifierad historiskt åtgärdad på observerad installation.** D-PDU-felet `0x50` vid CLL följdes av lyckat anrop efter korrigering av flaggpekaren. Se [D-PDU-referensen](dpdu-api-reference.md).
