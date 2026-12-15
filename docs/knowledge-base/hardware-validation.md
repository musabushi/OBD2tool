# Hårdvaruverifiering

**Dokumenterad projektmetod.** Använd lägsta nivå som kan besvara frågan. Ta [tillstånd för utrustning och fordonskommunikation](diagnostic-safety.md) före prov som behöver den.

| Nivå | Vad som kan beläggas | Lämpligt underlag |
|---|---|---|
| Parser och domäntjänst | Tolkning, längd, enheter och resultatstatus | Oberoende testvektorer och negativa fall |
| Simulator och API-dubbel | Integrerat arbetsflöde, filteranrop, timeout och livscykel | In-memory bridge, native testdubbel eller sanerad återspelning |
| Lokal installation | PE-arkitektur, version, register och konfiguration | Skrivskyddad metadata |
| Adapter och länk | Identifierad adapter, DLL och öppnad länk för just den kombinationen | Stegvisa statusar från godkänt utrustningsprov |
| Full diagnostik | Giltigt avkodat svar från den avsedda styrenheten | Godkänt prov med dokumenterad profil och svarsursprung |

För varje körning, dokumentera commit, relevant SDK/API/driver, plattform, adapter och transport, testnivå, faktiska assertions och resultat. Använd sanerad profilinformation och dokumentera vilket steg som kom längst.

**Verifierad historisk baslinje vid `51e8aaa`.** Release-bygg med 0 fel och varningar. Huvudsviten rapporterade 452 godkända. Värdprojektets två passrapporter avslutades tidigt och verifierade ingen riktig värd/DLL. Auto-Scan skrev testfiler utanför tempkopian. Kontrollera skrivväg före nästa körning. [Testprojekt](../../tests/AudiAI.Tests/AudiAI.Tests.csproj) · [Värdtester](../../tests/AudiAI.J2534HostTests/J2534HostTests.cs) · [Kända problem](known-issues.md)

**Verifierad offline i T1-arbetskopian på `2728f78`.** Release-bygg av lösningen och TP20-proben med .NET SDK 10.0.405 gav 0 varningar och 0 fel. 123 riktade D-PDU-, sessions- och ISO-TP/J2534-fall passerade. Huvudsviten passerade 540 fall med publicerad bridge-processkontroll bortfiltrerad. Auto-Scan-testerna använder egen temporär rapportkatalog. TP20-probens metadataförkontroll matchade installerad VW OS x64 34.0.0 och MDF. ECU-läsning och fysisk återanslutning kräver nästa prov. [Regressionstester](../../tests/AudiAI.Tests/Pdu/Vas6154PduSessionTests.cs) · [Provplan](vas6154-hardware-test-plan.md)

**Fas 4, verifierad offline.** Release-bygg av lösningen och den separata TP20-proben gav 0 fel och varningar. Samtliga 604 fall i huvudsviten passerade, inklusive den publicerade x86-bridgen med simulator. Inga fall markerades som överhoppade av xUnit. Värdprojektets två passrapporter motsvarar oprovade grenar. `J2534PassThruApi_DelegatesToLoadedDll` returnerade på x64 och `J2534Host_AnswersOverRealProcess` returnerade eftersom `AUDIAI_J2534_HOST_EXE` saknades. Ingen fysisk adapter, ECU, native J2534-värd eller leverantörs-DLL verifierades i den körningen. [Värdtester](../../tests/AudiAI.J2534HostTests/J2534HostTests.cs) · [Provplan](vas6154-hardware-test-plan.md)

**Fas 5B, fysisk ECU-kommunikation verifierad.** VAS 6154A över USB och VW D-PDU 34.0.0 gav ett korrelerat TP2.0-svar från motorstyrdon 01 på BSE-fordonet. Svaret på `1A 9B` matchade ODIS byte för byte. [Fas 5B-rapport](vas6154-tp20-validation-2026-12-14.md) · [Förslag för fas 5C](../architecture/tp20-phase5c-production-plan.md)

**Fas 5C, verifierad offline.** J2534-värdprojektets två passrapporter motsvarar fortfarande oprovade grenar. `J2534PassThruApi_DelegatesToLoadedDll` returnerade på x64 och `J2534Host_AnswersOverRealProcess` returnerade eftersom `AUDIAI_J2534_HOST_EXE` saknades. Den publicerade x86-bridgen kördes separat med simulatorn i huvudsviten. Fysisk acceptans av TP2.0 i produktionsappen hör till fas 5D. [Värdtester](../../tests/AudiAI.J2534HostTests/J2534HostTests.cs) · [Acceptansprov](../architecture/tp20-phase5c-production-plan.md#physical-acceptance-for-the-production-path)
