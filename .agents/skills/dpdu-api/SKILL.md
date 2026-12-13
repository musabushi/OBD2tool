---
name: dpdu-api
description: Granska eller ändra Volkswagen D-PDU API, PDUAPI_VW.dll, VAS 6154/6154A, MDF, native ABI eller sessionsfel över USB/RNDIS och DoIP.
---

# dpdu-api

1. Identifiera exakt DLL-variant, version, bithet och tillhörande MDF. Följ `PduApi` och `Vas6154PduSession` från laddning till modul, CLL och primitiv.
2. Matcha exporter, pekare, fältstorlekar, alignment, calling convention och ägarskap mot leverantörens deklarationer. Skilj minne som appen allokerar från API-objekt som frigörs med leverantörens funktion.
3. Vid öppningsfel, logga steget och den direkta statusen. Kontrollera modulstatus och resursval före CLL. Kontrollera Create-flaggan vid `0x50`, och behandla en avvisad adressändring som obekräftad adressering.
4. Följ CoP-handle och svarskälla genom eventkedjan. Granska timeout, avbrott och städning även när native-anrop är synkrona. Utgå från [D-PDU-referensen](../../../docs/knowledge-base/dpdu-api-reference.md) och [VAS-referensen](../../../docs/knowledge-base/vas6154-reference.md).
