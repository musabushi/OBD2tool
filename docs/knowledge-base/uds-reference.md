# UDS

**Dokumenterad.** ISO 14229-1 definierar UDS-tjänster. Använd den revision som den aktuella ECU-profilen bygger på. `0x22` läser dataidentifierare och `0x19/0x02` läser DTC efter statusmask. Positiva svar måste korreleras med både tjänst och efterfrågat DID eller delfunktion. Hantera `0x7F` som negativt svar och håll tidsgräns, response pending och slutligt utfall åtskilda. [ISO 14229-1](https://www.iso.org/standard/87962.html)

| DID | Dokumenterad betydelse |
|---|---|
| `F190` | VIN |
| `F191` | Fordonstillverkarens ECU-hårdvarunummer |
| `F197` | Systemnamn eller motortyp |
| `F199` | Programmeringsdatum |

Använd källans fullständiga definition för övriga DID och koda dem enligt respektive profildata. Ett standardiserat DID har villkorat stöd per ECU. Datatyp och kodning ska beläggas för den aktuella tillämpningen. [PEAK Systems PCAN-UDS](https://www.peak-system.com/produktcd/Develop/PC%20interfaces/Windows/HighLayerProtocols/PCAN-UDS/PCAN-UDS-API_UserMan_eng.pdf#page=85)

**Verifierad i kod.** Projektets `UdsService` och `UdsProtocol` bygger de läsande tjänsterna. `EcuIdentificationService` innehåller avvikande DID-etiketter. **Obekräftad.** Övrigt VAG-specifikt DID-stöd och Measuring Values per ECU. [UDS-tjänster](../../src/AudiAI.Communication/Uds/) · [Kända problem](known-issues.md)
