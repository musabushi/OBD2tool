# VAS 6154 och 6154A

| Väg | Bevis från inventeringen |
|---|---|
| VW D-PDU via USB | **Fysiskt verifierad fram till öppen logisk länk.** Den 13 december 2026 accepterade VW D-PDU 34.0.0 explicit URID-tabell för `0x7E0/0x7E8`. Den första ECU-läsningen gav timeout. [Provresultat](vas6154-usb-validation-2026-12-13.md) |
| Direkt WinUSB | **Verifierad i kod.** Experimentell väg med bulkändpunkter och egna formatantaganden. **Obekräftad** med verklig enhet. |
| RNDIS | **Dokumenterad lokalt.** En ansluten 6154A visade sig som RNDIS-nätverksenhet. Det beskriver värdanslutningen och säger i sig inget om ECU-protokollet. |
| DoIP | **Dokumenterad i installerad MDF** som protokollprofil. **Verifierad i kod** som ofullständig TCP-väg i appen. Fordonsidentifiering, routingaktivering och diagnostikutbyte är **obekräftade**. |

**Verifierad i miljön.** Lokala OS/OE-installationer hade x64-version 34.0.0 av `PDUAPI_VW.dll`. Appen hade också en versionsbunden VCTool-sökväg. Kontrollera filversion, PE-arkitektur och matchande MDF/CDF innan observationer återanvänds i en annan installation. [USB-utredning](../VAS6154A-USB-INVESTIGATION.md) · [Lokala D-PDU-installationer](../PDUAPI-VW-D-PDU.md) · [ISO DoIP](https://www.iso.org/obp/ui/en/#iso:std:iso:13400:-2:ed-3:v1:en)

**Obekräftad.** Giltiga ECU-svar hela vägen från appen, övriga 6154-varianter samt andra DLL- eller firmwareversioner. Se [verifieringsnivåer](hardware-validation.md).

[Uppföljande USB-prov med VW:s OBD-profil](vas6154-obd-profile-2026-12-13.md) nådde COMM_STARTED. Mode 01 PID 00 saknade verifierat ECU-svar. Omläsningen gav D-PDU-händelse `0x104/0x131`. [Provplan för Fas 1A](vas6154-hardware-test-plan.md)

## Gränser vid fler fordonsplattformar

| Kodväg | Nuvarande avgränsning |
|---|---|
| D-PDU ISO-TP | Sessionshanteraren väljer en fysisk normaladresserad 11-bitars VW-profil på DLC 6/14 med ett URID och MDF:s motorpar. Val av en annan ECU kräver belagt buss- och protokollval, resurs, adresseringsformat och både sänd- och svarsadress. Open/URID bekräftar länkens konfiguration. |
| Rå CAN och J2534 | `IsoTpFraming` och den enkla assembleraren ligger utanför den ordinarie D-PDU-vägen. D-PDU och J2534 ISO15765 tillhandahåller redan applikationspayload. Rå-CAN-kvalificering kräver verifierad källfiltrering, följdnummer och flow control. Bryggans befintliga J2534-UDS-rutt använder `request + 8` och ska inte återanvändas som generell VAG-adressering. |
| KWP2000 över VW TP 2.0 | Den separata proben låser till VW OS 34.0.0, MDF-protokoll 100, DLC 6/14, logisk adress 01 och kontrollerade INIT- och URID-värden. VW API sköter TP-kanalen. ODIS verifierade protokollet för sin BSE/SIMOS71-session. Kopplingen till DiagCore-provet märkt BGU är obekräftad. DiagCore behöver OS/MDF- och ECU-specifika belägg före bredare stöd. |

Den tidigare provnotens BGU-uppgift och ODIS-rapportens BSE/SIMOS71 behöver hållas isär vid val av definition. Transportval ska grundas på observerad ECU och versionsbunden profil. Den statiska UDS-katalogen märker sina adressförslag som obekräftade. En framtida skanning över flera styrenheter behöver verifierade rutter per fordonsprofil. [UDS-katalog](../../src/AudiAI.Vehicle/UdsCatalogue.cs) · [ECU-adressering](ecu-addressing.md) · [KWP2000](kwp2000-reference.md) · [J2534](j2534-reference.md)
