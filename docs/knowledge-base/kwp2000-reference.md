# KWP2000

## Fas 1B · avgränsat läsprov

**Verifierad referens i privat ODIS-rapport, 13 december 2026.** Sida 1 anger BSE 1,6 l 75 kW, VAS 6154A USB och VW 34.0.0. Sida 2 anger 0001 Motorelektronik, KWP2000/TP20, SIMOS71 1.6l 2V, 06A906033EH, H03 och 9429. Den lokala ODIS-loggen bekräftar BSE-valet och ECU-identifikationen. Sambandet med det tidigare DiagCore-provet märkt BGU är obekräftat. Det provet saknar ett fordons-ID och giltig ECU-identifikation att jämföra. Rapporten belägger inte exakt förfrågan eller byteformat. [T1:s identitetskontroll](../research/T1-PROTOCOL-VALIDATION.md#vehicle-identity)

**Verifierat offline.** [Provverktyget](../../tools/AudiAI.Tp20Probe/Program.cs) med enbart argumentet `KWP2000/TP20` matchar installerad DLL-version och MDF för modultyp 14, protokoll 100 och CAN på 6/14. UDS avvisas. Operatören anger observerad variant. Ingen automatisk fordonsdetektering sker.

**Testat med dubblar.** [Läsvägen](../../src/AudiAI.Communication/Pdu/VwTp20Identification.cs) kontrollerar INIT och UNIQUE_ID mot VW OS 34.0.0 MDF innan kanalstart. Kanalhanteringen lämnas till VW. Softing 11.32.002, `pdu_api.h` och demonstratorn ger generisk STARTCOMM-referens. [Exempel på VW TP 2.0](https://icanhack.nl/knowledge-base/diagnostics/vw-tp20/) ger läsbegäran `1A 9B` och svarsprefix `5A 9B` för en annan ECU. Stöd på SIMOS71 samt VW:s exakta startsekvens är obekräftade.

**Nästa separata prov efter godkännande.** Parkerat fordon, tändning på, ODIS och andra klienter stängda, en ledig USB-adapter. Endast vid uttryckligt val av `--read-ecu-01` gör verktyget ett kanalstartsförsök och högst en identifieringsläsning. Avbryt vid profilfel, uteblivet svar eller fel svarskälla. Ingen reservadress. Kräv avslutad CoP, matchande URID, positivt svar med data och lyckad städning. Verktyget visar endast datalängd. För verifierad identitet krävs dessutom belagd variantavkodning och jämförelse med rapporten.

## Referens från ODIS Service 26.0.1 den 13 december 2026

**Verifierad i ODIS-sessionen.** Den befintliga sessionsloggen `engine.log` med roterade delar visade VAS6154A över USB med Volkswagens D-PDU API. Vid 15.04.39 fick ODIS inget svar på Tester Present för motorns UDS-länk. Därefter gick `LL_EnginContrModul1KWP2000CAN20` till COMMUNICATION och ODIS registrerade flera lyckade svar. I statusöversikten hade 17 olika länkar med suffixet `KWP2000CAN20` status IDENTIFIED. Där ingick motorstyrdonet (diagnosadress 01, `Simos_EU_IV`) och gateway (19). Adresserna i översikten är logiska diagnosadresser.

**Kandidat för DiagCore.** Den lokala VW-filen `VW_PDUAPI_OS/MDF_VW.xml` beskriver resursen `VAS6154_TP20_CAN1_HS_OBD6_14` med `MSP_VW2000LP_on_TP20`. Exakt resursval, kanalparametrar och lästjänst i ODIS behöver ytterligare belägg. Det generella OBD-jobb som loggade ett parameterfel 15.06.32 avsåg fordonsinformation om körsträcka och bränsle. Orsaken till timeout för Mode 01 PID 00 i [det separata OBD-provet](vas6154-obd-profile-2026-12-13.md) är fortfarande öppen.

**Dokumenterad.** ISO 14230-familjen täcker KWP2000. Del 2 behandlar datalänken och del 3 applikationslagret. K-Line är en möjlig fysisk kommunikationsväg. ECU-variantens transport, initiering, header, adressering och timing behöver källbelägg innan en begäran tolkas eller implementeras. KWP2000-tjänster och fordonsspecifika datadefinitioner kan skilja sig från UDS även när en tjänst ser bekant ut. [ISO/TC 22/SC 31, katalog](https://committee.iso.org/committee/5383568/x/catalogue/)

**Belagt för VW:s transportlager.** TP1.6 och TP2.0 är skilda anslutningsorienterade CAN-transporter. VW:s MDF anger KWP1281 både med en egen K-Line-profil och över TP1.6. I ACTIA-spåret är `1A 9B` och `5A 9B` KWP-data i TP2.0-transporten. Det aktuella exemplaret behöver en egen tjänste- och variantdefinition. [ACTIA IME](https://www.ime-actia.de/en/vehicle-diagnostics/tp1-6-2-0/) · [SAE J3054](https://saemobilus.sae.org/standards/j3054_201501-tp16-vehicle-diagnostic-protocol) · [SAE J2819](https://saemobilus.sae.org/standards/j2819_201905-tp20-vehicle-diagnostic-protocol)

**Verifierad i kod.** J2534:s ABI-lager känner igen `iso9141`. Appens ordinarie J2534-diagnostik öppnar ISO15765. En protokollkonstant ger endast bevis för att identifieraren kan representeras. [J2534 ABI](../../src/AudiAI.Communication/J2534/J2534NativeAbi.cs) · [J2534-session](../../src/AudiAI.Communication/Sessions/J2534DiagnosticSession.cs)

**Obekräftad.** Inget generellt stöd för KWP2000, VAG KWP1281/KW1281 eller äldre tillverkarspecifika mätblock är belagt. Före implementation behövs en dokumenterad fordonsprofil med ECU, transport, verifierade lästjänster och sanerade referenssvar. Följ projektets [diagnostiksäkerhet](diagnostic-safety.md).
