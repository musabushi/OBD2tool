# Audi/VAG-kunskapsbas

Välj sidan som motsvarar arbetsuppgiften. [AGENTS.md](../../AGENTS.md) innehåller projektets gemensamma arbetsregler.

| Läs när du arbetar med | Referens |
|---|---|
| Diagnostikens lager och samverkan mellan styrenheter | [VAG-arkitektur](vag-architecture.md), [ECU-adressering](ecu-addressing.md) |
| Generiska utsläppsrelaterade funktioner, livedata och Freeze Frame | [OBD-II](obd2-protocols.md) |
| UDS-tjänster, negativa svar, DID och DTC | [UDS](uds-reference.md) |
| Äldre VAG-diagnostik och K-Line | [KWP2000](kwp2000-reference.md) |
| Leverantörs-API, ABI och VAS-transport | [D-PDU API](dpdu-api-reference.md), [VAS 6154/6154A](vas6154-reference.md) |
| PassThru, ISO15765, flow control och värdprocesser | [J2534](j2534-reference.md) |
| Trafikgränser, testupplägg och regressionsrisker | [Diagnostiksäkerhet](diagnostic-safety.md), [Hårdvaruverifiering](hardware-validation.md), [VAS 6154A-provplan](vas6154-hardware-test-plan.md), [Kända problem](known-issues.md) |
| Lokala och fjärranslutna utvecklarverktyg | [MCP](mcp.md) |
| Lokalt installerade diagnosprogram och källunderlag | [ODIS, VCTool och VCDS](local-diagnostic-references.md) |
| Produktbeslut och fasövergångar | [Produktprogram](../product/README.md), [Protokollstatus och källor](../architecture/protocol-architecture.md) |

## Bevisnivåer

- **Verifierad** betyder direkt observerad i kod, konfiguration, körning eller logg. Ange vilken nivå, version och miljö observationen avser.
- **Dokumenterad** betyder beskriven i en namngiven standard, leverantörskälla eller projektdokumentation. Ange källan och dess version när den påverkar tolkningen.
- **Antagen** betyder en hypotes som kan undersökas. Ange vilket bevis som skulle avgöra frågan.
- **Obekräftad** betyder att tillräckligt underlag för påståendet saknas.

Utgångspunkt är inventeringen den 12 december 2026 vid `51e8aaa`. Nuvarande kodbasbaslinje: `01b10a4` (Gate C hardware qualification enforced). Lägg till källhänvisning och avgränsning när en uppgift ändras. Märk tester, loggar och fångster med faktisk proveniens. Använd sanerade utdrag när beviset innehåller fordons- eller enhetsidentifierare.
