# VAS 6154A över USB den 13 december 2026

Fysiskt läsprov med användarens VAS 6154A och tändningen på. Den ursprungliga provnoten anger Audi A3 8P 2007 med 1.6 BGU. Fordonsidentiteten och motorkoden verifierades inte i provet. Windows 26H2, build 26300.10253. Ett x64-testverktyg anropade applikationens befintliga `Vas6154PduSession` från den byggda UI-1-versionen. Bascommit var `51e8aaa` med lokala ändringar. VW OS-paketets `PDUAPI_VW.dll` hade filversion 34.0.0. Testet gick direkt via D-PDU utan transportfallback. [T1:s identitetskontroll](../research/T1-PROTOCOL-VALIDATION.md#vehicle-identity)

| Steg | Fysiskt resultat |
|---|---|
| USB och adapteridentifiering | Windows visade `VAS6154 (USB)` som startad nätverksenhet. VW D-PDU listade VAS-modultyp `0x0E` som tillgänglig `0x8063` från processen med åtkomst till USB-nätverket. Processen med begränsad nätverksåtkomst listade endast tre J2534-poster. |
| Modulanslutning | `PDUModuleConnect` returnerade `0x00`. `PDUGetStatus` returnerade `0x00` och modulstatus `0x8060` (READY). |
| Logisk länk | VW API accepterade `ISO_15765_3_on_ISO_15765_2` på DLC-pinnarna 6 och 14. `PDUCreateComLogicalLink`, `PDUGetUniqueRespIdTable`, `PDUSetUniqueRespIdTable` för `0x7E0/0x7E8` med URID 1 samt `PDUConnect` returnerade `0x00`. |
| OBD-II Mode 01 PID 00 | `PDUStartComPrimitive` returnerade `0x00`. Ett felhändelseobjekt innehöll `0x103` med extra `0x133`. Inget verifierat `41 00` med matchande URID mottogs. |
| Motorvarvtal, ECU-spänning och VIN | Ej körda. Den första stödförfrågan måste lyckas innan de stegen. |
| Städning | `PDUCancelComPrimitive` returnerade `0x60`. `PDUDisconnect`, `PDUDestroyComLogicalLink`, `PDUModuleDisconnect` och `PDUDestruct` returnerade `0x00`. Sessionen var stängd. |

Softing 11.32.002 `PDUAPI_Demonstrator/pdu_api.h` definierar `0x103` som `PDU_ERR_EVT_RX_TIMEOUT` och `0x60` som `PDU_ERR_INVALID_HANDLE`. VW:s installerade `MDF_VW.xml` definierar `0x133` (307) som `ERR_APPLICATION_TIMEOUT`. API:t rapporterade alltså att det förväntade svaret uteblev inom tidsfönstret. Provet fastställde varken den första avvikelsen på CAN-bussen eller varför avbrottsanropet fick ett ogiltigt handtag. Inget VIN eller serienummer sparades i rapporten.

## Uppföljning

VW:s MDF har en separat resurs `VAS6154_OBD_CAN1_HS_OBD6_14` med protokollets kortnamn `ISO_OBD_on_ISO_15765_4`. Profilen anger `CP_RequestAddrMode=2` som standard. Dess OBD-initiering kan skicka en funktionsadresserad läsfråga som flera emissionsrelaterade styrenheter kan besvara. Nästa fysiska prov kräver ett eget godkännande för den omfattningen. Före körning ska startsekvensen och svarens korrelation verifieras offline. Ett eventuellt svar måste kopplas till sin faktiska svarskälla innan det tillskrivs motorstyrdonet. [ISO 22900-2, PDUConnect och OBD-initiering](https://previewnorm.com/iso/ISO%2022900-2-2022%20PDF.pdf#page=65) · [Softing D-PDU API](https://automotive.softing.com/fileadmin/sof-files/pdf/en/ae/data_sheets/software/Datenblatt-PDUAPI_en.pdf#page=2)

## Identifiering av provfiler

| Fil | SHA-256 |
|---|---|
| `AudiAI.Communication.dll` från UI-1 | `7dce2ffe0773fccd6039952fb965de8f8cd6cb44bb1fe4888d640a937e269185` |
| `VW_PDUAPI_OS/PDUAPI_VW.dll` | `0700df2d8839e4b01ed97bb77252fa0291ca6584ede97944abd3290db1847cbd` |
| `VW_PDUAPI_OS/MDF_VW.xml` | `83b43e5332a38ec26562961e8cb63219679dc6b0f664d50215e6ec9c6fa591d1` |
