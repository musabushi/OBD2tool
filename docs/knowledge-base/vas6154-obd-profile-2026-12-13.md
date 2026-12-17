# VAS 6154A över USB med VW:s OBD-profil

Den 13 december 2026 kördes två läsande försök med tändningen på efter ägarens godkännande. Windows visade en startad VAS6154 (USB). Det separata x64-provverktyget använde VW OS 34.0.0, projektets befintliga D-PDU-bibliotek från UI-1 samt kompletterande native-anrop för OBD-initiering, parametrar och händelser. Den fysiska körningen avsåg 11-bitars CAN över DLC 6/14. Den ordinarie WPF-appen ingick inte i provet.

## Resultat

| Steg | Observation |
|---|---|
| Förkontroll | Release-bygget av provverktyget gav 0 fel och 0 varningar. Offlinekontrollerna godkände strukturlängder, källkontroller, PID-eko, svarslängd och bitfält. |
| Modul och länk | VAS nådde READY `0x8060`. VW:s `ISO_OBD_on_ISO_15765_4`, protokoll-ID 10, gick att öppna. Verktyget kontrollerade funktionsadressering, `0x7DF`, format 5 och avstängd TesterPresent. Det aktiverade sändningsindikering före anslutning. |
| Första försöket | `STARTCOMM` med Mode 01 PID 00 och URID `PDU_ID_UNDEF` avslutades med `0x8012`. Ingen verifierad källa. |
| Ny session med händelsekontroll | Länkstatus gick från `0x8051` till `0x8052` (COMM_STARTED). `STARTCOMM` avslutades efter cirka 152 ms. Endast statushändelser observerades. Ingen sändningsindikering och inget ECU-resultat registrerades. `CP_Baudrate` lästes som 500000, vilket även är MDF-standardvärdet. Faktisk busshastighet är obekräftad. |
| Avgränsad omläsning | Efter avslutad `UPDATEPARAM` för URID 1 och svarskälla `0x7E8` skickades samma funktionsadresserade läsfråga via `SENDRECV`. Händelsen `0x104` med extra `0x131` kom efter cirka 147 ms. Primitiven avslutades med `0x8012`. |
| Avslut | Vid båda försöken returnerade `PDUDisconnect`, `PDUDestroyComLogicalLink`, `PDUModuleDisconnect` och `PDUDestruct` noll. |

Ett verifierat `41 00` saknas. Varvtal, ECU-spänning och VIN hoppades därför över. Utfallen räcker inte för att avgöra om en fråga nådde bussen, om styrenheten svarade eller om ett svar filtrerades bort. Felhändelsen kommer från D-PDU. Den utgör ingen avläst fordonsfelkod.

## Källor och fortsatt avgränsning

VW:s lokala `VW_PDUAPI_OS/MDF_VW.xml` anger `ERR_RESPONSE_TIMEOUT` för ID 305 (`0x131`). Softing D-PDU API 11.32.002, `PDUAPI_Demonstrator/pdu_api.h`, anger `PDU_ERR_EVT_RX_ERROR` för händelse `0x104`. Softings `Documentation_PDU-API_ISO_OBD_on_ISO_15765_4.pdf` avsnitt 4.1.3, 4.1.6 och 4.2 beskriver startsekvens och svarskällor. Softing är referens för gränssnittet. VW:s beteende är belagt endast för observerade steg. [ISO 22900-2](https://www.iso.org/standard/78387.html)

Nästa kontroll är att jämföra VAS-enhetens sändningsindikering och svarshantering mot en fungerande referensläsning på samma fordon. Ett nytt fysiskt prov kräver ett eget beslut om omfattning. [Föregående prov med fysisk adressering](vas6154-usb-validation-2026-12-13.md)
