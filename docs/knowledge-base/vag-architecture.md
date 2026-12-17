# VAG-arkitektur

**Dokumenterad.** Håll fyra nivåer isär vid felsökning.

| Nivå | Exempel | Fråga |
|---|---|---|
| Diagnostiktjänst | OBD-II, UDS, KWP2000 | Vad frågar klienten efter och hur definieras svaret? |
| Diagnostiktransport | ISO-TP över CAN, DoIP, K-Line med relevant protokoll | Hur överförs och adresseras begäran? |
| Värdens adaptergräns | D-PDU eller J2534 | Vilken framinformation och vilket sessionsansvar hanterar leverantören? |
| Fordonstopologi | Gateway, buss och ECU | Vilken styrenhet nåddes i den aktuella variantens topologi? |

**Verifierad i kod.** `Vehicle` innehåller profiler för Audi, VW, Seat och Škoda samt VCDS-etiketter och en statisk UDS-katalog. `Communication` realiserar transport och session. VAG-katalogens etiketter kan beskriva en mätgrupp, dess fält och enheter. Liveavläsning av tillverkarspecifika grupper är **obekräftad** och kräver en verifierad tjänst, styrenhet och avkodning. [Fordonskatalog](../../src/AudiAI.Vehicle/UdsCatalogue.cs) · [VCDS-data](../VCDS-LABEL-DATA.md)

Välj [ECU-referensen](ecu-addressing.md) för topologi och identitet. [ISO 14229-1](https://www.iso.org/standard/87962.html) · [ISO 15765-2](https://www.iso.org/standard/84211.html)
