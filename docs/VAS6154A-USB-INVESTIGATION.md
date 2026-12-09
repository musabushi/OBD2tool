# VAS 6154A USB-utredning — mätchecklista

**Datum:** 2026-12-08  
**Projekt:** AUDI AI DIAGNOSTIC  
**Fordon:** Audi A3 8P, modellår 2007, 1.6 MPI (BGU)  
**Status:** Utredning pågår — ingen implementation påbörjad

---

## 1. Syfte

Dokumentera vilken information som måste samlas in om den fysiska VAS 6154A-kabeln när den är inkopplad via USB, innan någon USB-kommunikation implementeras. Inga ändringar görs i ODIS, drivrutiner, Windows-inställningar eller firmware. All insamling är skrivskyddad.

---

## 2. Förutsättningar

- VAS 6154A-kabeln är fysiskt inkopplad i USB-porten
- Ingen bil är nödvändigt för USB-utredningen (endast enhetsidentifiering)
- Windows 11
- PowerShell 5.1 eller 7.x
- Ingen ODIS-installation krävs eller modifieras

---

## 3. Insamlingschecklista

Följande information måste samlas in:

| # | Uppgift | Vad som behövs | Var det hittas |
|---|---------|----------------|----------------|
| 1 | USB VID/PID | Leverantörs- och produkt-ID (t.ex. VID_103A, PID_6154) | Enhetshanteraren → Egenskaper → Information → Hardware Ids |
| 2 | Hardware IDs | Fullständig PnP-enhetsidentifierare | Enhetshanteraren → Egenskaper → Information → Hardware Ids |
| 3 | PnP-enhetsnamn | Enhetens visningsnamn | Enhetshanteraren → Egenskaper → Allmänt |
| 4 | Enhetsstatus | "Den här enheten fungerar korrekt" eller felkod | Enhetshanteraren → Egenskaper → Allmänt → Enhetsstatus |
| 5 | Drivrutinsnamn | Drivrutinsfil som används | Enhetshanteraren → Egenskaper → Drivrutin → Drivrutinsfil |
| 6 | Drivrutinsleverantör | Vem som skrev drivrutinen | Enhetshanteraren → Egenskaper → Drivrutin → Drivrutinsleverantör |
| 7 | Drivrutinsversion | Versionsnummer | Enhetshanteraren → Egenskaper → Drivrutin → Drivrutinsversion |
| 8 | Drivrutinsdatum | Datum drivrutinen signerades | Enhetshanteraren → Egenskaper → Drivrutin → Drivrutinsdatum |
| 9 | Nätverksadapter | Om VAS visas som nätverksadapter (RNDIS) | Enhetshanteraren → Nätverksadapter |
| 10 | IP-konfiguration | IP-adress, undernät, gateway för VAS-adaptern | `ipconfig /all` eller PowerShell `Get-NetIPAddress` |
| 11 | TCP-portar | Vilka portar som lyssnar på VAS-adaptern | `netstat -ano` eller `Get-NetTCPConnection` |
| 12 | USB-port | Vilken USB-port/kontrollern enheten sitter i | Enhetshanteraren → USB-styrningsenheter |

---

## 4. PowerShell-insamlings-skript

Skriptet finns i `tools/VAS6154A-USB-Investigate.ps1`. Det samlar in all information ovan utan att ändra något i systemet.

Kör som vanligt användare (administratörsrättigheter krävs inte för de flesta delar):

```powershell
.\tools\VAS6154A-USB-Investigate.ps1
```

Skriptet skriver ut:
- USB-enheter med VID/PID
- PnP-enheter med namn, status, drivrutinsinformation
- Nätverksadaptrar med IP-konfiguration
- Aktiva TCP-anslutningar och lyssnande portar

Spara utdata till en fil för jämförelse före/efter:

```powershell
.\tools\VAS6154A-USB-Investigate.ps1 | Out-File -FilePath "vas-usb-investigation-20261208.txt" -Encoding utf8
```

---

## 5. DoIP- och port 13400-utredning (utan antaganden)

USB-vägen och DoIP-vägen är **två separata kommunikationsvägar**. Det går inte att anta att USB använder DoIP på port 13400 bara för att TCP/DoIP-vägen gör det.

### Stegvis utredning

1. **Identifiera nätverksadapter:** Är VAS 6154A synlig som en nätverksadapter i Windows när den är inkopplad via USB?
2. **Kontrollera IP:** Har adaptern en tilldelad IP-adress? Vilken?
3. **Testa port 13400:** Lyssnar VAS-adaptern på port 13400 över USB-nätverksgränssnittet?
   ```powershell
   Test-NetConnection -ComputerName <VAS-IP> -Port 13400
   ```
4. **Testa andra portar:** Om 13400 inte svarar, vilka portar lyssnar adaptern på?
   ```powershell
   Get-NetTCPConnection -LocalPort * | Where-Object { $_.LocalAddress -eq <VAS-IP> }
   ```
5. **DoIP-paket:** Om port 13400 svarar, skickar VAS DoIP-paket (fordonsdiagnostik) eller något annat protokoll?
6. **Slutsats:** Använder USB-vägen DoIP, ett eget VAG-protokoll, eller något annat?

Dokumentera varje steg med utdata. Gissa inte protokollet baserat på TCP/DoIP-vägen.

---

## 6. Information som fortfarande krävs före implementation

> **Uppdatering 2026-12-09:** frågan om vilket protokoll enheten talar är besvarad via VW:s egen
> modulbeskrivning. `CDF_VW.xml` visar att OBD-kontaktens pinnar 3, 11, 12 och 13 är **Ethernet**
> (Rx+/Rx−/Tx+/Tx−), och att VAS6154 presenteras som nätverksadapter. Enheten är alltså
> Ethernet-over-USB, inte seriell USB. VW:s `PDUAPI_VW.dll` (D-PDU API, ISO 22900-2) är den avsedda
> vägen in: `PDUModuleConnect` → `PDUCreateComLogicalLink` → `PDUConnect(protocol)`.
> Fullständig karta över funktioner, protokoll och pinnar: [`PDUAPI-VW-D-PDU.md`](PDUAPI-VW-D-PDU.md).
> Det som återstår är att verifiera att `PDUModuleConnect` faktiskt lyckas mot den inkopplade
> enheten — det är ännu inte kört.

Följande måste vara bekräftat innan någon VAS USB-kod skrivs:

- [x] USB VID/PID är identifierat (`USB\VID_103A&PID_6154\111111`)
- [x] Hardware IDs är dokumenterade
- [x] PnP-enhetsnamn och status är kända
- [ ] Drivrutinsnamn, leverantör och version är dokumenterade
- [x] Det är klart att VAS visas som nätverksadapter (`Net`), inte ren USB-enhet
- [x] Protokollet är klarlagt: DoIP (ISO 13400) över Ethernet, via D-PDU API
- [ ] `PDUModuleConnect` mot VAS6154A är verifierat
- [ ] IP-konfiguration efter `PDUModuleConnect` är känd
- [ ] Det är klart vilken port (om någon) som lyssnar för diagnostik efter anslutning
- [ ] Ingen ODIS- eller drivrutinsändring har gjorts

---

## 7. Säkerhetsregler

| Regel | Motivering |
|-------|------------|
| Inga ändringar i ODIS | ODIS är tredjepartsprogramvara, inte del av detta projekt |
| Inga drivrutinsändringar | Kan påverka annan programvara och systemstabilitet |
| Inga Windows-inställningsändringar | Håller miljön oförändrad för återupprepbarhet |
| Inga firmwareändringar på VAS 6154A | Kan göra kabeln obrukbar |
| Ingen VAS-kommunikation innan mätningar | Förhindrar gissningar och påhittad protokollimplementering |
| Befintlig J2534- och OBD-II-funktionalitet förblir oförändrad | Ingen regression i redan levererad funktionalitet |

---

## 8. Nästa steg efter mätning

När all information i checklistan är insamlad:

1. Utvärdera om USB-vägen kan implementeras som en `IOBDIIClient` (samma mönster som J2534-bryggan)
2. Skapa designförslag för VAS USB-transport
3. Implementera och testa med simulerad VAS-enhet
4. Verifiera med riktig kabel och bil (endast läsning)
