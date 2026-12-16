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
