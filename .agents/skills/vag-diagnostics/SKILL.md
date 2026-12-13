---
name: vag-diagnostics
description: Analysera VAG-diagnostik för Audi, Volkswagen, Seat och Škoda när arbetet gäller OBD-II, UDS, KWP2000, fordonstopologi, ECU-adresser, DTC, DID eller Measuring Values.
---

# vag-diagnostics

1. Fastställ fordonsprofil, ECU-variant, diagnostiktjänst och transport. Håll CAN, ISO-TP, K-Line och gatewayrouting skilda från tjänstelagret.
2. Följ begäran från `AudiAI.Vehicle` till diagnostiktjänsten och svarstolken. För Measuring Values anger källan grupp eller DID, representation, skala och enhet. En VCDS-etikett dokumenterar metadata och räcker inte som belägg för ECU-stöd.
3. Bevara separat ursprung för generisk OBD, standard-UDS och tillverkarspecifika VAG-uppgifter. Kontrollera tjänst, svarskällan, ekon och längder. Dokumentera osäkerhet på den aktuella profilen.
4. Välj relevant referens för [OBD-II](../../../docs/knowledge-base/obd2-protocols.md), [UDS](../../../docs/knowledge-base/uds-reference.md), [KWP2000](../../../docs/knowledge-base/kwp2000-reference.md) eller [ECU-adressering](../../../docs/knowledge-base/ecu-addressing.md).
