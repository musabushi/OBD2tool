# Protokollarkitektur

Buss, transport, diagnostiktjänst och OEM-skydd är separata lager. En protokollprofil anger vem som äger segmentering, adresseringsformat, länklivscykel, timeout och svarsvalidering. En tjänst får bara använda en rutt vars adapterkapabiliteter och fordonsdefinitioner matchar.

## Protokollkarta och nuläge

| Teknik | Lager | Status i projektet | Underlag och beslut inför utökning |
|---|---|---|---|
| KWP1281 | Legacy-diagnostik | Planerad utredning | Källbelagd initiering, blockhantering och transport per ECU. Förutsätt varken K-Line eller TP 1.6 enbart från tjänstenamnet. [SAE J2818](https://saemobilus.sae.org/standards/j2818_201905-keyword-protocol-1281) · [ACTIA IME](https://www.ime-actia.de/en/vehicle-diagnostics/tp1-6-2-0/) |
| KWP2000 | Diagnostiktjänst med transportprofil | Planerad utredning | Skilj ISO 14230-profilen för K-Line från belagda VAG-profiler över TP. [ISO 14230-2](https://www.iso.org/standard/69115.html) · [ACTIA IME](https://www.ime-actia.de/en/vehicle-diagnostics/tp1-6-2-0/) |
| ISO 9141-2 | Länk och emissionsrelaterad transportprofil | Namnmappning och simulerad kanal i J2534. Ingen verifierad fysisk kedja i appen. | Verifiera initieringsläge, adapterprofil och positiva/svaga svar på dokumenterad ECU. [ISO 9141-2](https://www.iso.org/standard/16738.html) |
| K-Line | Fysiskt medium | Planerad utredning | Kräver belagd adapter, fysisk anslutning och separat länkprofil. [ISO 14230-2](https://www.iso.org/standard/69115.html) |
| Klassisk CAN | Datalänk | Kodvägar via adapter. Historiskt öppnad VAS-länk. | Skilj rå CAN från adapterhanterad transport. Kontrollera adressformat, filter och tidsbudget. [ISO 11898-1](https://www.iso.org/standard/86384.html) |
| VAG TP 1.6 / TP 2.0 | Två VAG-transporter över CAN | Planerade utredningar | Kvalificera vardera separat. Kräv dokumenterad fordonsprofil och godkända referenssvar. [SAE J3054](https://saemobilus.sae.org/standards/j3054_201501-tp16-vehicle-diagnostic-protocol) · [ACTIA IME](https://www.ime-actia.de/en/vehicle-diagnostics/tp1-6-2-0/) |
| ISO-TP | Transport över CAN | Implementerat delvis. Fas 1A har URID-regressioner för D-PDU. J2534 med normal 11-bitars adressering är testad med drivrutinsdubbel. | Kvalificera segmentering, flow control och adresseringsform per fysisk adapter och fordonsprofil. [ISO 15765-2](https://www.iso.org/standard/84211.html) · [D-PDU-referens](../knowledge-base/dpdu-api-reference.md) · [J2534-referens](../knowledge-base/j2534-reference.md) |
| OBD-II/EOBD | Emissionsrelaterade tjänster | Implementerade läsdelar, simulatortestade. Fysiskt ECU-svar väntar verifiering. | Klassificera generiskt stöd per tjänst och transport. Håll Freeze Frame och ECU-identitet källförankrade. [SAE J1979](https://saemobilus.sae.org/standards/j1979_200204-e-e-diagnostic-test-modes-equivalent-iso-dis-15031-5april-30-2002) · [OBD-II-referens](../knowledge-base/obd2-protocols.md) |
| UDS | Diagnostiktjänst | Läsdelar implementerade och testade med dubblar. Adressering per ECU är ofullständig. | Belägg varje DID och delfunktion. Hantera svarsursprung, slutligt negativt svar och väntande svar separat. [ISO 14229-1](https://www.iso.org/standard/87962.html) · [UDS-referens](../knowledge-base/uds-reference.md) |
| DoIP | Identifiering, routing och transport över IP | TCP-stomme och leverantörsprofil i MDF. End-to-end-diagnostik är planerad. | En socket, identifierad enhet, aktiverad rutt och verifierat ECU-svar är skilda händelser. Modellera direkt DoIP och leverantörshanterad DoIP separat. [ISO 13400-2](https://www.iso.org/standard/13400-2) |
| CAN FD | Datalänk | Planerad, fysiskt obekräftad | Kräv dokumenterat stöd för aktuell adapter, driver, buss och transportprofil. Versionsmärk CAN FD separat från klassisk CAN. [ISO 11898-1](https://www.iso.org/standard/86384.html) |
| SFD | Åtkomstpolicy | Ingen integration. Separat framtida utredning. | Endast officiellt tillåten, dokumenterad integration med rätt roll, verksamhetskontext och åtgärdsauktorisation. En utgången behörighet visas som blockerad. [Volkswagen erWin, ODIS och SFD](https://erwin.vwgroup-datahub.com/odis-requirements) |

## Val av rutt

1. Börja med den valda adapterns verifierbara förmågor och en betrodd fordonspaketversion. Vid okänd profil erbjuds ett begränsat standardflöde där en säker rutt kan beläggas.
2. Skapa kandidatvägar från profilen och kända gateways. Pröva bara tillåtna läsoperationer med explicita mål, begränsad sändfrekvens och avbrott. Undvik att prova hela adressrymden eller härleda svarskälla med generella offset.
3. Korrelation använder sessions-id, kanal och operation samt förväntat mål och tjänst. Vid D-PDU ingår URID och CoP. Vid J2534 tillkommer verifierat filter och svarshuvud enligt vald kanal.
4. Rapportera observerat protokoll först efter validerat svar. Behåll även avvisade resultatklassningar. Ett TCP-svar, ansluten USB-enhet eller listat protokoll är en separat observation.
5. Vid ny transport måste implementationen klara oberoende källvektorer, fel- och avbrottsfall, simulerad hel väg och ett separat godkänt fysiskt försök innan stöd markeras verifierat.

Protokollrev och källversion följer varje definition. En aktuell standardreferens ersätter inte den revision som en äldre ECU faktiskt följer. [ECU-adressering](../knowledge-base/ecu-addressing.md)
