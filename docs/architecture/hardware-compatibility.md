# Hårdvarumatris

**Baslinje för planeringsbeslut.** Kodstöd, simulatorprov, installation, adapter/länkprov och verifierat ECU-svar är separata kolumner. Ett leverantörspåstående hör till installations- eller dokumentationsunderlag. En fysisk verifiering gäller den testade kombinationen och kan inte överföras mellan närliggande modeller.

| Kombination | Kodbana i projektet | Offlineunderlag | Fysiskt underlag i projektet | Nästa bevis |
|---|---|---|---|---|
| Original VAS 6154A över USB med VW D-PDU 34.0.0 x64 | Fas 1A, fysisk CAN-länk med URID | ABI-dubblar, 51 riktade D-PDU- och sessionstester för Fas 1A | [USB-provet](../knowledge-base/vas6154-usb-validation-2026-12-13.md) verifierade modul, CLL, URID-konfiguration och anslutning. [OBD-profilen i separat provverktyg](../knowledge-base/vas6154-obd-profile-2026-12-13.md) nådde COMM_STARTED. ECU-svar saknas. | Jämför med en godkänd referensläsning på samma fordon. |
| Original VAS 6154 | Delad VW D-PDU-väg har moduldetektion | Ingen separat verifierad modellmatris | Ingen fysisk diagnos på denna modell belagd | Kontrollera egen firmware, DLL och enhetsvariant. |
| VAS 6154A med VW 34.0.0 x64 | Fas 1B, separat KWP2000/TP20-prov för 01 | Lokal MDF-matchning och testdubblar | ODIS bekräftar protokollet på testbilen. Egen kanal och läsning oprövade. | [Provplan och källor](../knowledge-base/kwp2000-reference.md) |
| VAS 6154/6154A med direkt WinUSB | Experimentell separat kodväg | Testdubbel | Ingen verifierad direkt bulkdiagnostik | Kvalificera egen dokumenterad transport innan produktstöd övervägs. |
| VAS och DoIP | TCP-stomme och DoIP-profil i leverantörens MDF | Inget fullständigt protokollprov belagt | Ingen verifierad DoIP ECU-läsning | Verifiera identifiering, routing, ECU-respons och återanslutning på rätt fysisk väg. |
| MongoosePro JLR, lokal x86 `monpj432.dll` 1.1.16.0 | x86-värd och CAN-kanal. Känd ISO15765-avvikelse. | Simulator och ABI-metadata. Värdtest har i tidigare körning kunnat avslutas före verkligt prov. | Historiskt lyckad Open/Close. Senare enhet ej ansluten. Ingen full VAG ECU-läsning belagd. | Korrigera API-kontraktet och kvalificera godkänd testkombination. |
| Generiska J2534-adaptrar | Register- och PE-upptäckt samt gemensam hostmodell | Delad kod och simulator. Drivrutinsspecifik testmatris saknas. | Ingen generell fysisk verifiering | Kvalificera en produkt, driver, bithet och funktion i taget. |
| Övrig kompatibel D-PDU VCI | Möjlig återanvändning av kontrakt. Ingen verifierad providerprofil. | Standard och leverantörsdokument | Obekräftad | ABI-/MDF-prov, resursval och verifierat ECU-svar. |
| ELM327 | Planerad seriell provider för ett begränsat OBD-flöde | Chipleverantörens beskrivning | Obekräftad | Verifiera faktisk hårdvaru- och firmwarevariant samt emissionsprotokoll. |
| OBDLink | Planerad produktspecifik provider. EX över USB är kandidat. | Leverantörens dokumenterade protokoll för EX | Obekräftad | Kvalificera en version per modell och funktion. |
| KKL | Planerad legacy-provider | K-Line- och legacykällor | Obekräftad | Kontrollera fysisk kompatibilitet, beteende och dokumenterad ECU-profil. |
| VAS 5054A | Planerad legacy-utredning | Historisk Volkswagen-dokumentation | Obekräftad | Kontrollera officiellt tillgänglig API- och OS-kombination samt bithet. |
| Direkt DoIP utan VCI | Planerad separat nätverksprovider | ISO-specifikation | Obekräftad | Verifiera godkänd nätverksväg, fordonsidentifiering, routing och ECU-protokoll. |
| CAN FD över valfri adapter | Planerat som separat länkprofil | ISO-specifikation | Obekräftad | Verifiera full länkväg på en specifik adapter och ECU före publicering. |

Primärkällor för leverantörsbeskrivningar. [VW VCI och ODIS](https://erwin.vwgroup-datahub.com/odis-requirements) · [Opus IVS-drivrutiner](https://opusivs.com/support/product-downloads/) · [ELM327](https://www.elmelectronics.com/products/ics/obd/) · [OBDLink EX](https://www.obdlink.com/products/obdlink-ex/) · [Historisk VAS 5054A-dokumentation](https://vw-us.erwin-store.com/erwin/download.sealed?articleId=167842#page=6)

Lokala bevis. [VAS 6154A och provplan](../knowledge-base/vas6154-hardware-test-plan.md) · [D-PDU efter Fas 1A](../knowledge-base/dpdu-api-reference.md) · [J2534-observationer](../knowledge-base/j2534-reference.md)
