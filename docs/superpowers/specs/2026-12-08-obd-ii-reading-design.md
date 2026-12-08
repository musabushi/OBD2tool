# Design: Fas 4 — OBD-II läsning (Mode 01, 02, 03, 07, 09)

**Datum:** 2026-12-08  
**Projekt:** AUDI AI DIAGNOSTIC  
**Status:** Godkänt av användaren (Alternativ A)  
**Fordon:** Audi A3 8P, modellår 2007, 1.6 MPI (BGU)

---

## 1. Intent och varför

Användaren vill läsa OBD-II-data från bilen: live data (Mode 01), frysbild (Mode 02), bekräftade felkoder (Mode 03), väntande felkoder (Mode 07) och fordonseinformation (Mode 09). Allt är **endast läsning** — inga felkoder rensas, ingen ECU-programmering, ingen kodning, ingen komponentaktivering.

Fas 3 levererade sessioner (J2534 via 32-bitarsvärd, VAS via TCP/DoIP) men bryggprotokollet stoppar vid `connect` (kanal öppnad). Det finns inget sätt att skicka OBD-II-förfrågningar eller ta emot svar.

---

## 2. Mål

| Mål | Kriterie |
|-----|----------|
| Transportoberoende OBD-II-lager | Samma OBD-II-kod fungerar oavsett om transporten är J2534-brygga eller VAS TCP |
| Protokollhantering separerad från hårdvara | OBD-II-kodning/dekodning är oberoende av J2534/TCP |
| Förberedd för J2534/Mongoose + framtida VAS | J2534 fungerar direkt; VAS-addon kräver bara en ny transportimplementering |
| Mode 01–03, 07, 09 implementerade | Följande PIDs och funktioner kan läsas från riktig bil |
| Tester med simulerad ECU | Inget test kräver riktig hårdvara |
| Felhantering | Timeouts, ogiltiga svar, kommunikationsfel hanteras |
| Dokumentation | Tydlig skillnad mellan implementerat och simulerat |

---

## 3. Icke-mål (anti-goals)

- **Ingen Mode 04** (radering av felkoder) — uttryckligen förbjuden av användaren
- **Ingen ECU-programmering eller kodning**
- **Ingen komponentaktivering** (aktuatorer, reläer, etc.)
- **Ingen påhittad fordonsdata** — alla mätvärden kommer från riktig läsning eller simulerad ECU i tester
- **Ingen automatisk anslutning** — användaren kopplar manuellt per gränssnitt (befintligt beslut)

---

## 4. Arkitektur

### Lager (transportberoende →beroende)

```
AudiAI.App (UI, ViewModels)
   └─> AudiAI.Vehicle (ObdIIService, ObdIIPidCatalogue, ObdIIModeHandler)
        └─> AudiAI.Core.Abstractions (IOBDIIClient)
             ├─> AudiAI.Communication.ObdII (ObdIIClient över BridgeClient)
             │     └─> AudiAI.Communication.Bridge (BridgeClient, BridgeServer)
             │           └─> AudiAI.J2534Host (J2534PassThruApi: WriteMsgs/ReadMsgs)
             └─> Tester (SimulatedObdIIClient över SimulatedPassThru)
```

### Ansvarsfördelning per lager

| Lager | Ansvar |
|-------|--------|
| **App** | Visa data, hantera användarval, inget protokoll |
| **Vehicle** | `ObdIIService` — hög nivå, anropar `IOBDIIClient`, tolkar svar till `SensorReading`/`DtcRecord` |
| **Core Abstractions** | `IOBDIIClient` — `SendRequest(byte[])` / `ReceiveResponse()` | transportoberoende |
| **Communication.ObdII** | `ObdIIClient` — implementerar `IOBDIIClient` över `BridgeClient` |
| **Communication.Bridge** | `BridgeClient`/`BridgeServer` — JSON-linjeprotokoll med `obdRequest` metod |
| **J2534Host** | `J2534PassThruApi` — `PassThruWriteMsgs`/`PassThruReadMsgs` mot vendor-DLL |
| **Tester** | `SimulatedPassThru` — in-memory ECU-simulering |

---

## 5. Bryggprotokollutökning

Ny metod `obdRequest` läggs till i `BridgeMethods`. Protokollversion bumpas till 2 (icke-bakåtkompatibel — båda sidor måste överensstämma).

**Request:**
```json
{"v":2,"id":5,"method":"obdRequest","params":{"channelId":3,"data":"02010C"}}
```

**Response:**
```json
{"v":2,"id":5,"ok":true,"result":{"data":"410C0B2B"}}
```

Fel svar:
```json
{"v":2,"id":5,"ok":false,"error":{"code":"PassThruError","message":"ERR_BUFFER_EMPTY","j2534Status":16}}
```

### IPassThruApi utökning

```csharp
int WriteMsgs(int channelId, byte[] data);
int ReadMsgs(int channelId, byte[] buffer, out int numMsgs, int timeout);
```

Läggs till i `IPassThruApi` (Core), implementeras i `J2534PassThruApi` (riktig) och `SimulatedPassThru` (test).

---

## 6. OBD-II protokollspecifikation (ISO 15765-2 / CAN)

### Request frame (Mode + PID + data)

| Byte 0 | Byte 1 | Byte 2+ |
|--------|--------|---------|
| Mode (0x01-0x09) | PID | Optional data bytes |

### Response frame

| Byte 0 | Byte 1 | Byte 2+ |
|--------|--------|---------|
| Mode | 0x40 | PID | Data bytes |

Svarets första byte är `mode | 0x40` (t.ex. Mode 01 → 0x41).

### Stödda PIDs (initial, från ObdSensorCatalogue)

| PID | Namn | Mode | Skala |
|-----|------|------|-------|
| 0x00 | PIDs stödda (01-20) | 01 | Bitmap |
| 0x05 | Kylvätsketemperatur | 01 | A - 40 |
| 0x06 | Korttidsbränsletrim B1 | 01 | A*100/128 - 100 |
| 0x0C | Motorvarvtal | 01 | ((A*256)+B)/4 |
| 0x0D | Fordonshastighet | 01 | A |
| 0x0F | Insugslufttemperatur | 01 | A - 40 |
| 0x10 | Luftmassa MAF | 01 | ((A*256)+B)*0.01 |
| 0x11 | Gasspjällsläge | 01 | A*100/255 |
| 0x14 | O2 Bank1 Sensor1 spänning | 01 | A*0.005 |
| 0x42 | Styrdonsspänning | 01 | ((A*256)+B)*0.001 |
| 0x44 | Lambda Bank1 | 01 | ((A*256)+B)*2/65536 |

### Multi-frame svar

ISO 15765-2 kan dela upp svar i flera ramar (Flow Control, Consecutive Frames). Initial implementering stöder **single-frame svar endast** (upp till 7 data bytes). Multi-frame markeras som framtida arbete.

---

## 7. Filer att skapa/modifiera

### Skapa (nya filer)

| Fil | Ansvar |
|-----|--------|
| `src/AudiAI.Core/ObdII/ObdIIMode.cs` | Mode-konstanter (01, 02, 03, 07, 09) |
| `src/AudiAI.Core/ObdII/ObdIIRequest.cs` | OBD-II begäransram |
| `src/AudiAI.Core/ObdII/ObdIIResponse.cs` | OBD-II svarsram |
| `src/AudiAI.Core/Abstractions/IOBDIIClient.cs` | Transportoberoende klientgränssnitt |
| `src/AudiAI.Communication/ObdII/ObdIIClient.cs` | Klient över BridgeClient |
| `src/AudiAI.Communication/ObdII/ObdIIProtocol.cs` | Kodning/dekodning av OBD-II ramar |
| `src/AudiAI.Communication/ObdII/ObdIIModeHandler.cs` | Mode-specifik hantering (01, 02, 03, 07, 09) |
| `src/AudiAI.Vehicle/ObdII/ObdIIService.cs` | Hög nivå-tjänst för OBD-II-läsning |
| `src/AudiAI.Vehicle/ObdII/ObdIIPidCatalogue.cs` | PID-katalog för A3 8P BGU |
| `tests/AudiAI.Tests/ObdII/SimulatedEcu.cs` | Simulerad ECU för tester |
| `tests/AudiAI.Tests/ObdII/ObdIIProtocolTests.cs` | Protokollkodning-tester |
| `tests/AudiAI.Tests/ObdII/ObdIIClientTests.cs` | Klient-tester med simulerad ECU |

### Modifiera (befintliga filer)

| Fil | Ändring |
|-----|---------|
| `src/AudiAI.Core/Bridge/BridgeMethods.cs` | Lägg till `ObdRequest = "obdRequest"` |
| `src/AudiAI.Core/Bridge/BridgeMessages.cs` | Lägg till `ObdRequestParams`, `ObdRequestResult` |
| `src/AudiAI.Core/Bridge/BridgeProtocol.cs` | Bump `Version` till 2 |
| `src/AudiAI.Core/Abstractions/IPassThruApi.cs` | Lägg till `WriteMsgs`, `ReadMsgs` |
| `src/AudiAI.Communication/Bridge/BridgeServer.cs` | Hantera `obdRequest` metod |
| `src/AudiAI.Communication/J2534/J2534PassThruApi.cs` | Implementera `WriteMsgs`/`ReadMsgs` |
| `src/AudiAI.Communication/Bridge/SimulatedPassThru.cs` | Implementera `WriteMsgs`/`ReadMsgs` |

---

## 8. Felhantering

| Fel | Hantering |
|-----|-----------|
| Timeout (inget svar inom X ms) | `OperationResult.Failed` med tidsgräns-meddelande |
| Ogiltigt svar (felaktig längd, felaktigt mode) | `OperationResult.Failed` med protokollfel |
| Kommunikationsfel (brott på brygga/TCP) | `BridgeException` vidarebefordras, session markeras stängd |
| ECU svarar inte stödd PID | `OperationResult.NotSupported` |
| Multi-frame svar (ej stödd initialt) | `OperationResult.NotSupported` med meddelande |

---

## 9. Teststrategi

- **Protokolltester**: Kodning/dekodning av OBD-II ramar, inget hårdvara behövs
- **Klienttester**: `SimulatedEcu` svarar på Mode 01/02/03/07/09 förfrågningar, verifierar att klienten tolkar korrekt
- **Felhanteringstester**: Timeout, ogiltigt svar, frånkoppling under läsning
- **Inga tester kräver riktig bil eller kabel**

---

## 10. Implementerat vs simulerat

| Funktion | Status |
|----------|--------|
| Transportoberoende `IOBDIIClient` | Implementerat |
| OBD-II protokollkodning/dekodning | Implementerat |
| Mode 01 (live data, PIDs) | Implementerat |
| Mode 02 (freeze frame) | Implementerat |
| Mode 03 (bekräftade DTC) | Implementerat |
| Mode 07 (väntande DTC) | Implementerat |
| Mode 09 (fordonseinformation) | Implementerat |
| J2534-transport (WriteMsgs/ReadMsgs) | Implementerat (otestat mot riktig bil) |
| VAS-transport | Ej implementerat (Item 2, väntar på hårdvarumätning) |
| Multi-frame ISO 15765-2 | Ej implementerat (framtida arbete) |
| Simulerad ECU i tester | Implementerat |

---

## 11. Öppna frågor (inte blockerande)

- Multi-frame ISO 15765-2 stöd (svar > 7 bytes) skjuts till senare fas
- Baudrate och protokollval per fordon modelleras som parametrar, inte auto-detektiv
