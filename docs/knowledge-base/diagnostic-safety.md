# Diagnostiksäkerhet

**Dokumenterad projektregel.** Appens omfattning är läsande diagnostik. Tillåt tjänster och delfunktioner uttryckligen vid den faktiska sändgränsen. Validera ramen innan den skickas. Låt användaren fatta ett separat beslut om uppdrag som påverkar fordonets tillstånd, till exempel DTC-rensning, coding, adaptation, aktivering, Basic Settings, säkerhetsåtkomst och flashning.

- Kör simulator eller testdubblar som standard. Utrustningsprov kräver uttryckligt tillstånd för aktuell miljö, transport och läsoperation. Avsluta provet vid oväntad ECU, oväntad trafik eller oklarhet om adress eller kommando.
- Behandla uteblivet svar, negativt svar, fel styrenhet, felaktig data och giltigt tomt resultat som skilda tillstånd. Visa friskstatus först när den avsedda avläsningen har lyckats.
- Håll hemligheter, VIN, serienummer och råa fångster utanför Git. För över endast sanerade utdrag till dokumentation eller externa verktyg.
- Windows-policy, drivrutiner, firmware och leverantörsfiler hanteras separat från projektets utveckling.

**Verifierad i kod och med testdubbel.** Den gemensamma bridge-servern kontrollerar OBD-II-läge och nyttolastformat samt UDS-tjänst, underfunktion och längd före anrop till pass-thru-drivrutinen. OBD-policy omfattar appens läsflöden för Mode 01, 02, 03, 07 och 09. UDS återanvänder Core-regeln för läsning av ett DID och DTC efter statusmask. Testerna verifierar både noll drivrutinsanrop för avvisade begäranden och oförändrad vidarebefordran av tillåtna begäranden. [BridgeServer](../../src/AudiAI.Communication/Bridge/BridgeServer.cs) · [Regressionstester](../../tests/AudiAI.Tests/BridgeServerTests.cs)
