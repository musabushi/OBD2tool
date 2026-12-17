---
name: automotive-research
description: Systematisk forskning för fordonsdiagnostik: protokoll, VAG-fordon, öppen källkod, implementationsmönster. Utför faser R0–R5, leverera källförankrade fynd till docs/research/.
---

# automotive-research

1. **Fas R0 – Initialisering** (utförd). Läsa AGENTS.md, kunskapsbas, produkt- och arkitekturdokument. Skapa skill och forskningskatalog. Identifiera luckor.

2. **Fas R1 – Lokal mjukvaruinventering** (pågående). Skriftligt granska installerade verktyg: VCDS 26.9.0 (etiketter, AutoScan.txt), ODIS Engineering 22.0.0 / OS 26.0.1, VCTool 2.6.1.2, VW D-PDU API 34.0.0 (OE/OS/VCTool), VAS 6154A USB/RNDIS/DoIP, MongoosePro JLR 1.1.16.0. Extrahera: MDF-profilparametrar, D-PDU resurs/CLL/URID, J2534-registrering, KWP2000/TP2.0-sekvens från ODIS-logg. Ingen körning, ingen modifiering.

3. **Fas R2 – Öppen källkod**. Utvärdera: python-OBD, python-udsoncan, python-can-isotp, odxtools, AndrOBD, OVMS, Scapy/Wireshark automotive, C#/.NET J2534/ISO-TP/UDS/KWP2000/DoIP. För varje: licens, underhåll, protokoll, kvalitet, .NET 10-användbarhet,beroenden. Avgränsa GPL-kod till referens; MIT/Apache/BSD kan anpassas med upphovsrättsnotis.

4. **Fas R3 – Protokollkunskap**. Dokumentera med källhänvisning: SAE J1979, ISO 14229 (UDS), ISO 15765-2 (ISO-TP), ISO 14230 (KWP2000), VW TP1.6/TP2.0, ISO 13400 (DoIP), SAE J2534, ISO 22900-2 (D-PDU), ODX/ASAM, SFD. Skilja verifierat/dokumenterat/antaget/obekräftat.

5. **Fas R4 – VAG-fordonsdatabas**. Plattformar (PQ35, MQB, MLB, MEB, PPE), motorkoder, ECU-adresser, gateway-topologi, protokoll per ECU, VIN-avkodning, DTC, Measuring Values. Aldrig uppfinna data.

6. **Fas R5 – Utvecklingsacceleration**. Jämför mot DiagCore AI: återanvändbar kod, fel, luckor, arkitekturförbättringar, teststrategier, rekommenderade bibliotek. Uppdatera DIAGNOSTICS-HANDOFF.md och APPLICATION-HANDOFF.md med åtgärdsbara fynd.

**Bevisnivåer** (per kunskapsbas): Verifierad = observerad i kod/konfiguration/körning/logg. Dokumenterad = standard/leverantörsdoc/projektdoc. Antagen = hypotes med prövbart kriterium. Obekräftad = otillräckligt underlag.

**Restriktioner**: Ingen produktionskodändring. Ingen hårdvarukörning. Ingen skyddad dataextraktion. Ingen commit/push utan godkännande.