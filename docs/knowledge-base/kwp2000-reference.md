# KWP2000

## Fas 1B · avgränsat läsprov

**Verifierad referens i privat ODIS-rapport, 13 december 2026.** Sida 1 anger BSE 1,6 l 75 kW, VAS 6154A USB och VW 34.0.0. BSE avviker från appens BGU-profil. Kontrollera motorkoden separat före val av motorspecifika data. Sida 2 anger 0001 Motorelektronik, KWP2000/TP20, SIMOS71 1.6l 2V, 06A906033EH, H03 och 9429. Rapporten är inget bevis för exakt förfrågan eller byteformat.

**Verifierat offline.** [Provverktyget](../../tools/AudiAI.Tp20Probe/Program.cs) med enbart argumentet `KWP2000/TP20` matchar installerad DLL-version och MDF för modultyp 14, protokoll 100 och CAN på 6/14. UDS avvisas. Operatören anger observerad variant. Ingen automatisk fordonsdetektering sker.

**Testat med dubblar.** [Läsvägen](../../src/AudiAI.Communication/Pdu/VwTp20Identification.cs) kontrollerar INIT och UNIQUE_ID mot VW OS 34.0.0 MDF innan kanalstart. Kanalhanteringen lämnas till VW. Softing 11.32.002, `pdu_api.h` och demonstratorn ger generisk STARTCOMM-referens. [Exempel på VW TP 2.0](https://icanhack.nl/knowledge-base/diagnostics/vw-tp20/) ger läsbegäran `1A 9B` och svarsprefix `5A 9B` för en annan ECU.

**Fysisk verifiering (Checkpoint `e0ed0b48130fb74f60dfbe3117a8b75b70dd55b4`, 16 december 2026).** Parkerat fordon, tändning på, ODIS och andra klienter stängda, VAS 6154A USB, VW D-PDU OS 34.0.0. Förfrågan `--read-ecu-01` utförde kanalstart och identifieringsläsning. Resultat:
- TP2.0 resurs `VAS6154_TP20_CAN1_HS_OBD6_14` (protokoll 100) upptäckt vid körning
- Kanalparametrar: DestAddr=1, TesterAddr=0, PhysIdFormat=0, PhysReqIdSetup=512, PhysRespIdSetup=513, PhysReqIdCon=1856, PhysRespIdCon=768
- KWP2000 `1A 9B` → positivt `5A 9B` + 48 byte (byte-för-byte match mot ODIS-logg)
- Hållbar 60-sekunders session, kontrollerad omkoppling, fullständig native-städning
- Ett intermittent leverantörsdokumenterat anslutningstimeout, auktoriserad återhämtning lyckades

**Avgränsningar**: BSE ≠ BGU (katalogprofil). SIMOS71 ≠ Simos_EU_IV (ODIS-etikett). TP2.0-kanalidentifier är dynamiskt förhandlade (DestAddr/TesterAddr) ≠ ISO-TP 0x7E0/0x7E8. Ingen UDS på denna ECU (Tester Present timeout bekräftat).

**Nästa separata prov efter godkännande.** Endast vid uttryckligt val av `--read-ecu-01` gör verktyget ett kanalstartsförsök och högst en identifieringsläsning. Avbryt vid profilfel, uteblivet svar eller fel svarskälla. Ingen reservadress. Kräv avslutad CoP, matchande URID, positivt svar med data och lyckad städning. Verktyget visar endast datalängd. För verifierad identitet krävs dessutom belagd variantavkodning och jämförelse med rapporten.

## Verifierade KWP2000-tjänster för BSE/SIMOS71 (2026-12-16)

| Tjänst | Begäran | Svar | Status | Bevis |
|--------|---------|------|--------|-------|
| ECU Identification | `1A 9B` | `5A 9B` + 48 byte | ✅ **FYSISKT VERIFIERAD** | Byte-för-byte match ODIS; checkpoint `e0ed0b4` |
| Stored DTC Retrieval | Okänd (troligen `18`/`58` eller leverantörsspecifik) | — | 🚫 **BLOCKERAD** | Ingen auktoritativ tjänstdefinition + referenssvar för BSE/SIMOS71 |
| Measuring Blocks (MWB) | Leverantörsspecifik (troligen `21`/`61` eller `22`/`62` + blocknr) | — | 🚫 **BLOCKERAD** | Ingen MWB-definition + skalning för BSE/SIMOS71 |
| VIN-avläsning | Okänd (UDS `0x22 F190` ej bekräftad på KWP) | — | 🚫 **BLOCKERAD** | Ingen tjänstdefinition + referenssvar |
| ECU HW/SW Version | Del av `1A 9B` svar | 48 byte i svar | ⚠️ **DELVis** | Full parsing av `5A 9B` nyttolast krävs |

## Offline Decoder Milestone (Checkpoint `84999b0`, 17 Dec 2026)

En återanvändbar **offline** mätblock-avkodare har implementerats utan fysisk transportberoende.

| Komponent | Källa | Status |
|-----------|-------|--------|
| Formeltabell (167 formler, ID 1–181) | `kw1281test` `Blocks/SensorValue.cs` (MIT, Greg Menounos) | **OFFLINE VERIFIERAD** — enhetstestade mot upstream testvektorer |
| Gruppavläsning (eko + 3-byte celler, trailing 0x25 trim) | `kw1281test` `Tester.Kwp2000Diag.ReadKwp2000MeasuringBlock` | **OFFLINE VERIFIERAD** — enhetstestade med syntetiska vektorer |
| Etikettkorrelation (VCDS .lbl → grupp/fält metadata) | `VagLabelLibrary` + `VagMeasuringBlockDecoder` | **OFFLINE VERIFIERAD** — enhetstestade med temporära label-filer |

**Upstream pinnad:** `gmenounos/kw1281test@1725b4fad9b616c7e8967fe9366d1929b65398ae` (v1.0.15, 2026-12-16, MIT-licens)

**Licensmeddelande bevarat** i `VagMeasuringBlockDecoder.cs` header.

### Vad den Offline Avkodaren INTE Ger
- ECU-specifik gruppnummer → fält-mappning för BSE/SIMOS71
- Fysisk adressering (CAN-ID) för TP2.0 mätblockbegäran
- Sessionskrav bekräftelse (om `0x10` startDiagnosticSession krävs före `0x21` på denna variant)
- Tidsparametrar (P2/P3/P4) för tjänst 0x21 på TP2.0
- Negativt svar-hantering för BSE/SIMOS71-specifika NRC:er

## Referens från ODIS Service 26.0.1 den 13 december 2026

**Verifierad i ODIS på testfordonet Audi A3 8P.** Den befintliga sessionsloggen `engine.log` med roterade delar visade VAS6154A över USB med Volkswagens D-PDU API. Vid 15.04.39 fick ODIS inget svar på Tester Present för motorns UDS-länk. Därefter gick `LL_EnginContrModul1KWP2000CAN20` till COMMUNICATION och ODIS registrerade flera lyckade svar. I statusöversikten hade 17 olika länkar med suffixet `KWP2000CAN20` status IDENTIFIED. Där ingick motorstyrdonet (diagnosadress 01, `Simos_EU_IV`) och gateway (19). Adresserna i översikten är logiska diagnosadresser.

**Viktig avgränsning**: ODIS-loggen visar `Simos_EU_IV` som variantetikett. Den fysiskt verifierade ECU:n (BSE/SIMOS71, delnr 06A906033EH, SW 9429) är en annan variant. ODIS-loggen ger **transportnivå-bevis** (TP2.0 COMMUNICATION state), men **inte** tjänstnivå-bevis för BSE/SIMOS71-specifika tjänster.

**Kandidat för DiagCore.** Den lokala VW-filen `VW_PDUAPI_OS/MDF_VW.xml` beskriver resursen `VAS6154_TP20_CAN1_HS_OBD6_14` med `MSP_VW2000LP_on_TP20`. Implementationen i `VwTp20Identification.cs` utför runtime-resursvalidering, TP2.0-kanalstart och KWP2000 `1A 9B` identifiering. Exakta övriga KWP2000-tjänster för BSE/SIMOS71 kräver separat bevis.

**Dokumenterad.** ISO 14230-familjen täcker KWP2000. Del 2 behandlar datalänken och del 3 applikationslagret. K-Line är en möjlig fysisk kommunikationsväg. ECU-variantens transport, initiering, header, adressering och timing behöver källbelägg innan en begäran tolkas eller implementeras. KWP2000-tjänster och fordonsspecifika datadefinitioner kan skilja sig från UDS även när en tjänst ser bekant ut. [ISO/TC 22/SC 31, katalog](https://committee.iso.org/committee/5383568/x/catalogue/)

**Verifierad i kod.** J2534:s ABI-lager känner igen `iso9141`. Appens ordinarie J2534-diagnostik öppnar ISO15765. En protokollkonstant ger endast bevis för att identifieraren kan representeras. [J2534 ABI](../../src/AudiAI.Communication/J2534/J2534NativeAbi.cs) · [J2534-session](../../src/AudiAI.Communication/Sessions/J2534DiagnosticSession.cs)

**Princip för implementation (per diagnostiksäkerhet.md):** Ingen KWP2000-tjänst implementeras utan auktoritativ tjänstdefinition + sanerat referenssvar från verifierat verktyg (ODIS/VCDS) på den specifika ECU-varianten. Se [kwp2000-bse-simos71-research.md](kwp2000-bse-simos71-research.md) för detaljerad status per tjänst.
