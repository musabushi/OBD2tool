# Test- och valideringsstrategi

Testa till den lägsta nivå som kan motbevisa påståendet. Ett lyckat prov får bara flytta stödstatus på den nivå som faktiskt kontrollerades. Krav och testvektorer ska peka på rätt revision och dokumenterad fordonsprofil.

## Bevisstege

| Nivå | Vad verifieras | Exempel på bevis |
|---|---|---|
| E0. Källa | Specifikationen gäller vald profil och tillåten funktion | Normutgåva, leverantörsheader, licensierad definition, sanerad referens |
| E1. Kod och oberoende vektor | Parser, avkodning, adressering och negativa fall | Deterministisk vektor med förväntat utfall från separat källa |
| E2. Simulator, replay eller testdubbel | Normala ingångar, transportkontrakt, sessionshantering och felvägar | Fake-native delegate/host, återspelad eller syntetisk payload med tydligt ursprung |
| E3. Installation och adapter | Bithet, leverantörsversion, upptäckt och kanal/CLL | Register/PE-metadata eller godkänt bänkprov. Separera metadata från öppnad länk. |
| E4. Fysiskt ECU-svar | Funktion, rätt källa och korrelation i specifik kombination | Separat godkänd provplan med modell, adapter, firmware, OS, API och resultat per läsoperation |
| E5. Arbetsflöde | UI, session, historik, PDF och AI visar samma bevisade utfall | Dokumenterad praktisk resa med reproducerbart dataunderlag och granskad rapport |

E1 och E2 visar kod- och simuleringsläge. E4 krävs för publicerad fysisk funktion. Om adapter, driver, resursprofil, programversion eller fordonsdefinition ändras behöver tillämpligheten på tidigare bevis bedömas igen. [Kompatibilitet](hardware-compatibility.md)

## Regressioner som skyddar diagnosresultatet

- **Protokoll och källa.** Fel ECU/adress, fel CoP/URID, fel tjänsteeko eller identifierare, fel längd, flera svar, negativa svar, pendling, fel tidsordning, datagap och avbrott. Vid delvis scan verifieras att misslyckad DTC-läsning aldrig visas som frisk.
- **Transport och host.** Fel bithet/DLL, saknat API, avvisat ID, misslyckad filterinstallation, upprepade öppningar, timeout, cancellation, fel vid städning och värdkrasch. D-PDU-regressionerna för Create-flaggor/0x50, URID/0x63 och fel svarskälla bibehålls. J2534 provas på faktiskt värdgränssnitt med test-DLL.
- **Sändpolicy.** Tillåt bara typade operationer för aktivt mål och vald miljö. Testdubbel ska registrera noll native-sändningar vid blockerad begäran. Vid en godkänd framtida skrivfunktion, prova fel mål, förlorad länk, utgången behörighet, omval, nekad bekräftelse och rapportering av okänt utfall utan automatiskt omprov.
- **Definitioner och lagring.** Fel paketversion, skadade referenser, konflikter, äldre data, backfill, transaktion och omstart. Simulerad/fysisk status bevaras genom historik och export. Testa omställning från gammalt schema på isolerad kopia.
- **Desktop och AI.** WPF på STA med riktiga resurser, alla vyer, tangentbord, DPI och sv/en. Prova felrader i tabell och graf. AI testas med sanerade uppgifter, källhänvisningar, nätverksfel, motsägande resultat och frånvaro av föreslagen sändåtgärd. Grundfunktioner fungerar offline.

## Faser och körregler

Kör berört testprojekt med filter före hela verifieringen. Inför isolerad logg- och rapportkatalog så att Auto Scan kan köras med övriga tester. Registrera exekverade och faktiskt hoppade fall. Ett tidigt returfall som inte utför sitt påstående får inte räknas som godkänt hårdvarubevis. Före fasgodkännande sparas Release-byggets status, berörda testresultat, aktuella baslinjedifferenser och eventuella blockerare.

Fas 1A gav Release-bygg med 0 fel/varningar, 464 godkända i den filtrerade huvudsviten och 51 riktade D-PDU-/sessionstester. Tre Auto-Scan-fall uteslöts för deras kända skrivsidoeffekt. Den här planeringen bygger på det historiska resultatet och genomför inga nya hårdvaruprov. [Historiska provnivåer](../knowledge-base/hardware-validation.md) · [Godkännandegrindar](../product/development-roadmap.md)

Använd godkänd körjournal för fysiska prov. Dokumentera transport, versionskombination, Utförd/Väntar/Blockerad, verklig svarskälla, gräns vid första fel och om återställning lyckades. Behåll lokal råevidens under åtkomstpolicy och länka till sanerad sammanfattning. [VAS USB-provplan](../knowledge-base/vas6154-hardware-test-plan.md)
