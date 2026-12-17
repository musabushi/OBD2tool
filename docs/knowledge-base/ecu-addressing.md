# ECU-adressering

**Dokumenterad.** Logisk styrenhetsadress, diagnostiktransportens käll- och måladress samt CAN-ID hör till skilda nivåer. VAG:s visningsadress för en styrenhet räcker ensam inte som källa för CAN- eller DoIP-adress. Välj funktionell eller fysisk adressering enligt tjänst och transportprofil. [ISO 15765-2](https://www.iso.org/standard/84211.html) · [ISO DoIP](https://www.iso.org/obp/ui/en/#iso:std:iso:13400:-2:ed-3:v1:en)

**Verifierad i kod.** `UdsCatalogue` innehåller statiska poster med overifierad status. VAS D-PDU använder en URID-post med ett explicit fysiskt begäran/svarspar. VAS godtar bara anrop för länkens konfigurerade begäran-adress och svar med motsvarande URID. Delar av J2534-koden använder fortfarande `request + 8`. **Dokumenterad i lokal VW-MDF.** D-PDU-profilens standardpar är `0x7E0`/`0x7E8`. Övriga ECU-poster kräver eget adresseringsunderlag. [UDS-katalog](../../src/AudiAI.Vehicle/UdsCatalogue.cs) · [D-PDU-referens](dpdu-api-reference.md)

**Verifierad från ODIS engine.log (2026-12-13).** Audi A3 8P (PQ35) motorstyrenhet (etikett `Simos_EU_IV` i ODIS) kommunicerar via KWP2000/TP2.0 (resurs `805502981`), INTE via UDS/ISO-TP. UDS-länken för motorn gav timeout på Tester Present. Gateway (19) svarade på 17 KWP2000CAN20-länkar med IDENTIFIED-status.

**Fysisk verifiering TP2.0 (Checkpoint `e0ed0b4`, 2026-12-16).** Audi A3 8P 2007, 1.6 **BSE** (ej BGU), **SIMOS71** (ej Simos_EU_IV), delnr 06A906033EH, SW 9429. TP2.0-kanalidentifier är **dynamiskt förhandlade** per MDF CPM_VWTP-parametrar: `DestAddr=1`, `TesterAddr=0`, `PhysReqIdCon=1856` (0x740), `PhysRespIdCon=768` (0x300). Dessa är **INTE** ekvivalenta med ISO-TP CAN-ID 0x7E0/0x7E8. KWP2000 `1A 9B` → `5A 9B` + 48 byte verifierat byte-för-byte mot ODIS.

**Verifierad från VCDS AutoScan.txt.** Chassikod `8P` (A3 8P) använder adress `00` = "full scan" (alla adresser 0x7E0–0x7EF). Äldre plattformar (PQ24, PQ34) har explicita adresslistor.

För en ny eller uppdaterad profil, registrera fordonsplattform, ECU-variant, transport, gateway eller buss, adresseringsform, sänd- och svarsadress och källan till uppgifterna. Verifiera att ett svar från en annan ECU inte accepteras för den valda profilen. **Antagen** används för en uttrycklig hypotes med ett prövbart kriterium. Poster utan belägg förblir **obekräftade**.
