# VAS 6154A — provplan för Fas 1A

**Status efter första godkända provet:** modul, logisk länk och URID-konfiguration verifierades. Den första ECU-läsningen gav timeout. [Provresultat 13 december 2026](vas6154-usb-validation-2026-12-13.md)

Varje fysisk körning kräver ägarens uttryckliga godkännande för den aktuella omfattningen. Avsett provobjekt är original VAS 6154A över USB med VW D-PDU API 34.0.0, på Audi A3 8P årsmodell 2007 med 1.6 BGU eller en av ägaren uttryckligen godkänd motsvarande profil. Provplanen begränsas till läsning från motor-ECU:n.

## Förutsättningar

- Notera commit, Windows-version, appens bithet, DLL-sökväg och filversion, MDF, adapterns modell, tillgänglig firmwareversion och fordonets profil. Förvara enhetsidentifierare lokalt och maskera VIN och serienummer i delade resultat.
- Bekräfta att den valda VAS-enheten är ansluten via USB och att konkurrerande diagnosprogram är stängda. Håll fordonet parkerat och följ dess verkstadsrutiner för tändning och spänningsförsörjning. Varvtalssteget kan köras med tändning på och stillastående motor.
- Bevara val, status och felkod per steg. Avbryt vid oväntad adapter, fel protokoll, obekräftat URID, otillåten trafik, förlorad länk eller misslyckad städning. Efter frånkoppling ska nästa försök börja med en ny öppning.

## Körordning och kriterier

| Steg | Gör vid godkänt prov | Godkänt resultat |
|---|---|---|
| 1. Adapteridentifiering | Inventera den installerade D-PDU DLL:en och listade moduler. Matcha den fysiskt valda VAS 6154A mot modul och USB-anslutning. | Rätt VAS-modell och leverantörs-API kan knytas till samma lokala prov. |
| 2. Modulanslutning | Öppna den valda modulen och kontrollera dess status. | `PDUModuleConnect` lyckas och modulen rapporterar `PDU_MODST_READY`. |
| 3. Logisk länk | Skapa vald ISO-TP-länk på DLC 6/14. Läs URID-mallen, sätt explicit `0x7E0/0x7E8` och anslut. | Get/Set URID och `PDUConnect` lyckas. Den logiska länken har ännu inget verifierat ECU-svar. |
| 4. PID-stöd | Läs OBD-II Mode 01 PID `00` på den öppna fysiska länken. | Rätt URID, positivt `41 00`, fyra byte stödbitfält och avslutad primitiv. Detta är den första bekräftelsen av ett ECU-svar. |
| 5. Motorvarvtal | Läs Mode 01 PID `0C` om rapporterat stöd. | Rätt URID, `41 0C` och två värdebyte. Kontrollera avkodningen mot förväntat motorläge. Noll kan vara giltigt med motorn av. |
| 6. ECU-rapporterad spänning | Läs stödblocket för PID `42` med Mode 01 och läs `42` om stödet finns. | Rätt URID, `41 42` och två värdebyte. Registrera detta som styrenhetens spänning. |
| 7. VIN | Läs Mode 09 PID `00` för stöd och därefter PID `02` där fordonet stöder det. | Rätt URID och giltigt VIN-svar enligt den aktuella OBD-profilen. Rapportera saknat stöd eller uteblivet svar separat. |
| 8. Stäng | Stäng från appen och kontrollera städsekvensen. | Primitiven är avslutad eller avbruten. Länk, modul och API stängs, och applikationen rapporterar inte längre ett verifierat svar på en öppen länk. |

Registrera första avvikande steg, direkt API-returkod och relevant felkontext. För diagnostiksteg skiljs korrekt positivt svar, korrekt negativt svar, frånvaro av stöd, timeout och obekräftad svarskälla åt. Rapportera endast de nivåer som faktiskt verifierats. [D-PDU-referensen](dpdu-api-reference.md) · [OBD-II](obd2-protocols.md) · [Hårdvaruverifiering](hardware-validation.md)
