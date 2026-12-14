# Volkswagen D-PDU API

**Dokumenterad.** ISO 22900-2 beskriver MVCI:s D-PDU API. Vid native-ändringar gäller rätt leverantörsheader och MDF för den valda DLL-versionen. [ISO 22900-2:2022](https://www.iso.org/standard/78387.html) · [Projektets D-PDU-utredning](../PDUAPI-VW-D-PDU.md)

**Verifierad i kod.** Flödet går via `PduApi` och `Vas6154PduSession` från laddning och modulstatus till `PDUCreateComLogicalLink`, `PDUConnect` och en `PDUStartComPrimitive` per sänd-/mottagoperation. Hantera länken och modulens livscykler separat. Korrelation kräver CoP-handle och när relevant svarskälla. Händelseobjekt från leverantören frigörs med API:ts destruktionsfunktion. [PduApi](../../src/AudiAI.Communication/Pdu/PduApi.cs) · [VAS-session](../../src/AudiAI.Communication/Sessions/Vas6154PduSession.cs)

| Fynd | Bevis |
|---|---|
| `0x00000050` vid CLL | **Dokumenterad.** Ogiltiga parametrar kan bland annat vara en nullpekare till Create-flaggan. **Verifierad i kod och historisk logg.** Före `a9fba88` skickades null. Interop-testet kontrollerar nu fyra nollställda flaggbyte och loggen visade därefter lyckad CLL. |
| `0x63` vid adressparameter | **Verifierad i lokal MDF och historisk logg.** `CP_CanPhysReqId` (61) och `CP_CanRespUSDTId` (64) är `UNIQUE_ID` och `PDU_PT_UNUM32` i `ISO_15765_3_on_ISO_15765_2`. `CP_CanPhysRespId` finns inte i den kontrollerade VW OS-MDF:n. Standardparet i profilen är `0x7E0/0x7E8`. ISO 22900-2 avsnitt 8.4.16 anger att `PDUSetComParam` kan rapportera `0x63` för `PDU_PC_UNIQUE_ID`. |
| DLL- och resursval | **Verifierad i kod.** Laddaren väljer utifrån miljövariabel eller kända sökvägar. Full versions- och resursförhandling ingick inte i inventerat läge. |

MDF-underlaget i inventeringen var `MDF_VW.xml` i `C:\Program Files\VW_PDUAPI_OS`. Sök upp protokollposten `ISO_15765_3_on_ISO_15765_2` och dess referenser till CAN-parametrarna. De protokollspecifika standardvärdena står vid referenserna, medan parameterklass och datatyp står i de globala definitionerna. Kontrollera båda i aktuell installation.

## Fas 1A — vald länk och svarsidentifiering

**Kontrollerat mot installerad VW OS 34.0.0.** Modultyp 14 deklarerar separata profiler för ISO-TP (protokoll 2), funktionell OBD (10), TP2.0 (100) och TP1.6 (101) även när pinnarna är desamma. Fas 4 frågar `PDUGetResourceIds` med vald modul, buss, protokoll och DLC-pinnar. Den öppnar en entydigt matchande resurs med det returnerade id:t och null för resurstuplets pekare. Profil 2 använder fysisk adressering som standard. Dess begärans- och svarsformat samt CAN-ID tillhör `UNIQUE_ID`. Profil 100 har egna `INIT`- och `UNIQUE_ID`-fält. Funktionell OBD och äldre VAG-profiler har avgränsade resursdefinitioner för upptäckt. [Resurs- och parametertabell](../research/T1-PROTOCOL-VALIDATION.md#installed-vw-os-3400) · [ISO 22900-2 §§8.4.9 och 8.4.25](https://previewnorm.com/iso/ISO%2022900-2-2022%20PDF.pdf#page=63)

**Dokumenterad mekanism.** ISO 22900-2 avsnitt 8.4.28.2 och 8.4.28.6 beskriver en fysisk länk med en URID-post. Appen läser leverantörens mall, kopierar parametrarna och ersätter de två belagda CAN-ID-värdena. Den skriver posten med ett appvalt URID medan länken är offline. Vid lyckad `PDUConnect` blir tabellen aktiv. Ett tabellbyte online har annan aktiveringssemantik och används inte här. [ISO 22900-2, `8.4.28.2 och figur 25](https://previewnorm.com/iso/ISO%2022900-2-2022%20PDF.pdf#page=100)

**Verifierad i kod och API-dubbel.** Appens ordinarie väg använder MDF-profilen med DLC 6/14 och `0x7E0/0x7E8`. Ett explicit fysiskt par används vid både OBD- och UDS-läsning när det anges för länken. UDS för andra CAN-ID avvisas före primitivstart. Både positivt och negativt matchningsmönster avgränsas till tabellens URID. Svar kontrolleras för CoP-handle, URID, tjänst, identifierare och terminal status. VAS-vägen validerar OBD-begärans längd och kontrollerar svarslängd för bland annat Mode 01-stödbitmap, varvtal och ECU-spänning. NRC `0x78` kräver ett efterföljande slutligt svar. [OBD-II](obd2-protocols.md) · [D-PDU-regressioner](../../tests/AudiAI.Tests/Pdu/Vas6154PduSessionTests.cs)

**Verifierad i kod och API-dubbel.** Vid en D-PDU-felhändelse behålls första felkoden och extra information medan eventkön följs fram till `FINISHED`, `CANCELLED` eller tidsgräns. En redan avläst terminalstatus för aktuell CoP avslutar väntan. `0x71` betyder tom eventkö. Om avbrott och kontroll av terminalstatus inte ger en säker länk stängs den, och en ny öppning ersätter den stängda sessionen. Flera tillgängliga VAS-enheter stoppas före modulanslutning och reservtransport. Tidsbudgeten täcker väntan på sessionslåset och operationen. Ett synkront native-anrop kan blockera längre än tidsbudgeten. [ISO 22900-2, avsnitt 8.4.17–8.4.19](https://previewnorm.com/iso/ISO%2022900-2-2022%20PDF.pdf#page=83) · [Sessionsregressioner](../../tests/AudiAI.Tests/Sessions/DiagnosticSessionManagerTests.cs)

**Fysiskt verifierad konfiguration.** VW OS 34.0.0 x64 accepterade läsning och inställning av URID-tabellen på den öppnade fysiska länken. Giltig svars-URID från ECU och upprepad lyckad läsning återstår. [USB-prov](vas6154-usb-validation-2026-12-13.md) · [Provplan](vas6154-hardware-test-plan.md)

**Avbrott och återanvändning.** ISO 22900-2 beskriver borttagning ur CoP-kön och övergång till `CANCELLED`. Anropet kan också lyckas när CoP redan är `FINISHED`. Fas 4 håller kvar sessionslåset och observerar den egna CoP:ns terminalhändelse under upp till 250 ms mellan native-anrop. Vid obekräftad terminalstatus stängs länken. Globalt länkfel stänger också länken. Ett pågående synkront native-anrop kan överskrida den hanterade tidsgränsen. VW-körningen återstår. [ISO 22900-2 §8.4.18](https://previewnorm.com/iso/ISO%2022900-2-2022%20PDF.pdf#page=85)

## Exporter och ABI-underlag

**Verifierad statiskt.** PE-exporttabellerna i de lokala VW OS-, VW OE- och VCTool-DLL:erna, x64 version 34.0.0, innehöll samtliga funktioner nedan. De tre MDF-filerna gav samma motorpar, fysiskt adresseringsläge 1 och format 5 för begäran och USDT-svar. Softings demonstrator beskriver format 5 som normal segmenterad 11-bitars CAN med flow control. DLL:erna kördes inte under Fas 1A. ABI jämfördes med de installerade leverantörsdefinitionerna i Softing D-PDU API 11.32.002, `PDUAPI_Demonstrator/pduapi_wrapper.h` och `pdu_api.h`, samt ISO. Softing-headern är en leverantörsreferens för ISO-gränssnittet. Någon VW-specifik C-header hittades inte i de kontrollerade VW-installationerna.

| Funktion | ABI och användning |
|---|---|
| `PDUGetVersion` | Modulhandtag och utpekad `PDU_VERSION_DATA` med fasta textfält samt versions- och hårdvarufält. Exporten är bekräftad. Appen förhandlar ännu ingen API-version. |
| `PDUGetResourceIds` | Modulhandtag, `PDU_RSC_DATA*` och `PDU_RSC_ID_ITEM**`. Kopiera den valda modulens resurs-id:n och frigör listan med `PDUDestroyItem`. |
| `PDUCreateComLogicalLink` | Modul, resursbeskrivning, resurs-id, tagg, utpekat länkhandtag och `PDU_FLAG_DATA*`. Giltig Create-flagga behålls. |
| `PDUSetComParam` | Modul, länk och `PDU_PARAM_ITEM*`. Används inte för de två adresserna. |
| `PDUGetUniqueRespIdTable` / `PDUSetUniqueRespIdTable` | Modul och länk samt tabellutpekare för Get, tabellpekare för Set. API-allokerad Get-tabell förstörs med `PDUDestroyItem` efter kopiering. Appens Set-tabell ägs av appen under anropet. |
| `PDUConnect` / `PDUDisconnect` / `PDUDestroyComLogicalLink` | Modul- och länkhandtag. Anslutning gör offline-konfigurationen aktiv. Stängning följs av destruktion av länken. |
| `PDUStartComPrimitive` | Modul, länk, typ, datalängd, payloadpekare, `PDU_COP_CTRL_DATA*`, tagg och utpekat CoP-handtag. |
| `PDUGetEventItem` / `PDUDestroyItem` | Modul, länk och `PDU_EVENT_ITEM**` vid läsning. Resultatdata inklusive URID kopieras före frigöring av objektet. |
| `PDUGetLastError` / `PDUCancelComPrimitive` | Felhämtning tar modul/länk och utpekare för eventkod, CoP, tidsstämpel och extra info. Avbrott tar modul, länk och CoP. |

Vid fel, spara direkt returstatus, modulstatus, valda resursuppgifter och giltig felkontext. Vid timeout, skilj tom eventkö, API-fel, avslutad primitiv och misslyckat avbrott. [Interop-test](../../tests/AudiAI.Tests/Pdu/PduApiInteropTests.cs) · [ISO 22900-2, CLL-parametrar](https://previewnorm.com/iso/ISO%2022900-2-2022%20PDF.pdf#page=63)
