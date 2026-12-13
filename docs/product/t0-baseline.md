# T0 — verifierad offlinebaslinje

**13 december 2026.** Underlag är `51e8aaa`, de lokala Fas 1A-ändringarna och T0:s isolering av Auto-Scan-rapporter.

| Kontroll | Resultat |
|---|---|
| Lösningens Release-bygg med `--no-restore` | 0 varningar, 0 fel. |
| Hela `AudiAI.Tests` i Release, utan testfilter | 467 godkända, 0 misslyckade och 0 hoppade över. De tre Auto-Scan-fallen ingår. |
| Ordinarie appkatalog före och efter testsuiten | Samma 27 Auto-Scan-rapporter. Filnamn, filstorlek och senaste skrivtid jämfördes. |
| Separat `AudiAI.J2534HostTests` | Byggdes. Tester kördes inte i T0. Vid tidigare körning lämnade två testfall metoden tidigt på den miljön. |

Auto-Scan-testen tilldelar en egen temporär rapportkatalog per test. Det första rapporttestet verifierar sökväg och innehåll för den faktiskt skrivna filen. Appens vanliga rapportkatalog kvarstår för ordinarie anrop. [Tjänsten](../../src/AudiAI.Communication/Uds/AutoScanService.cs) · [Testerna](../../tests/AudiAI.Tests/Uds/AutoScanServiceTests.cs)

Windows-enumerering verifierades efter USB-inkoppling. Windows rapporterade en `VAS6154 (USB)` i klassen `Net` med status `OK`. Endast enhetslistan lästes. T1:s D-PDU-länk och ECU-svar återstår att verifiera med testfordonet. [VAS 6154A-provplan](../knowledge-base/vas6154-hardware-test-plan.md)
