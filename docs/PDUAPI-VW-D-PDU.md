# PDUAPI_VW.dll — vad VW:s D-PDU API säger om VAG-diagnostik

**Datum:** 2026-12-09
**Projekt:** AUDI AI DIAGNOSTIC
**Fordon:** Audi A3 8P, modellår 2007, 1.6 MPI (BGU)
**Status:** Gränssnittet kartlagt (statisk analys av levererad artefakt). Ingen anropad funktion är körd mot bil.

---

## 1. Vad filen är

`PDUAPI_VW.dll` är Volkswagens modul för **D-PDU API (ISO 22900-2 / MVCI Part 2)**. Den är
gränssnittet som VCTool och ODIS använder för att nå en VAG-bil, oberoende av om hårdvaran är en
VAS 6154, en J2534-enhet, Vector-hårdvara eller DoIP direkt.

| Fakta | Värde |
| --- | --- |
| Sökväg | `C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll` |
| Storlek | 2 337 280 byte |
| Arkitektur | PE, amd64, 64-bit |
| SHA-256 | `0700df2d8839e4b01ed97bb77252fa0291ca6584ede97944abd3290db1847cbd` |
| Antal exporter | 29 |
| Version (MDF) | 34.0.0, MVCI Part 2 standard 2.2.0 |
| Leverantör (MDF) | Volkswagen AG |
| REA-Evidence | `ev_1eb6504242bd4a040b79ec581abad1b53f3b2a65bcbb43379863be55cb19e06f` |

Samma fil finns även i `C:\Program Files (x86)\VCTool\PDU-APIs\VW_D_PDU_API_VCTOOL_34_0_0_X64\`
och i `C:\Program Files\VW_PDUAPI_OS\`.

---

## 2. API-ytan: 29 exporterade funktioner

Alla namn har prefixet `PDU` och följer ISO 22900-2. Det betyder att den som kan standarden kan
använda VW:s API utan att dekompilera något.

```
PDUConstruct              PDUDestruct               PDUGetVersion
PDUGetModuleIds           PDUModuleConnect          PDUModuleDisconnect
PDUGetResourceIds         PDUGetResourceStatus      PDUGetConflictingResources
PDULockResource           PDUUnlockResource
PDUCreateComLogicalLink   PDUDestroyComLogicalLink  PDUConnect
PDUDisconnect             PDURegisterEventCallback  PDUGetEventItem
PDUStartComPrimitive      PDUCancelComPrimitive     PDUGetObjectId
PDUGetComParam            PDUSetComParam            PDUGetLastError
PDUGetUniqueRespIdTable   PDUSetUniqueRespIdTable   PDUIoCtl
PDUGetStatus              PDUGetTimestamp           PDUDestroyItem
```

Anropsordning enligt standarden:

```
PDUConstruct
  PDUGetModuleIds            → vilka gränssnitt som finns (VAS6154, J2534, Vector, DoIP ...)
    PDUModuleConnect         → öppna mot ett gränssnitt
      PDUGetResourceIds      → vilka protokoll/pinnar som är tillgängliga
        PDUCreateComLogicalLink(resourceId)
          PDUConnect(protocolId)          ← här bestäms t.ex. UDS på CAN eller KWP1281 på K-line
            PDUStartComPrimitive(...)     ← själva OBD/UDS-förfrågan
```

Exporterade funktioner är bara en katalog över API:t. **De visar inte** vad som skickas på bussen
vid en viss åtgärd — det avgörs av resurs/protokollval och av anroparen (VCTool/ODIS).

---

## 3. Resurskartan: vilka protokoll och pinnar som stöds

MDF-filen (`MDF_VW.xml`, 333 948 byte) listar 68 resurser. Detta är den mest användbara delen för
oss, eftersom den säger vilken teknik varje gränssnitt faktiskt kan tala.

### Gränssnitt (MODULETYPE)

| Modultyp | Resurser |
| --- | --- |
| Simulation | 17 |
| VAS6154 | 33 |
| VAS6154A | 33 |
| J2534 | 22 |
| Vector | 14 |
| MVCI_linux_SocketCAN | 14 |
| MVCI ISO 13400 DoIP (Entity/Vehicle/Group/Collection) | 0 (DoIP sker via protokollval) |

### Protokoll (PROTOCOL-ID i MDF)

| ID | Protokoll |Typisk användning |
| --- | --- | --- |
| 0 | ISO 14230-3 på ISO 14230-2 | KWP2000 på K-line |
| 1 | ISO 14230-3 på ISO 15765-2 | KWP2000 på CAN (TP2.0) |
| 2 | ISO 15765-3 på ISO 15765-2 | **UDS på CAN** |
| 10 | ISO OBD på ISO 15765-4 | **Vanlig OBD-II på CAN** |
| 17 | ISO 11898 RAW | Rå CAN |
| 100 | MSP_VW2000LP på TP20 | **VW:s eget transportprotokoll, CAN** |
| 101 | MSP_VW2000LP på TP16 | VW 2000LP på TP1.6 |
| 102–104 | KWP2000/KW1281-varianter | Äldre VAG (K-line) |
| 105 | ISO OBD på K-line | OBD-II på K-line |
| 106 | MSP_KW800 | KW800 (K-line) |
| 260 | ISO 14229-5 på ISO 13400-2 | **UDS på DoIP (Ethernet)** |

### Pinnar (DLC-pinout ur CDF_VW.xml)

| Pinne | Signal |
| --- | --- |
| 1 | KL15 (tändning) |
| 3, 11, 12, 13 | **Ethernet Rx+/Rx−/Tx+/Tx−** |
| 4, 5 | GND |
| 6 / 14 | HS-CAN1 H / L |
| 7 / 15 | K-line / L-line |
| 8 / 9 | LS-CAN2 H / L, **DoIP Enable** |
| 16 | VBat |

---

## 4. Vad detta betyder för projektet

### 4.1 VAS 6154-vägen (tidigare blockerad)

Den tidigare mätningen visade att VAS 6154A dyker upp som en **nätverksklassad USB-enhet**
(`USB\VID_103A&PID_6154`, klass `Net`) utan IP-adress, och att port 13400 inte lyssnade. CDF:n
förklarar varför: enheten har **Ethernet på OBD-pinnarna 3/11/12/13**, och drivrutinen exponerar den
som ett nätverksgränssnitt. Det är alltså inte en seriell USB-kabel — det är Ethernet-over-USB.

Slutsats: VAS-vägen går inte via "hitta en TCP-port på enheten", utan via
`PDUModuleConnect` mot VAS6154-modulen, som själv konfigurerar nätverksgränssnittet och sedan talar
DoIP/UDS. Att återimplementera det för hand är möjligt men onödigt — API:t finns redan lokalt.

**Detta är inte verifierat i drift.** Vi vet att API:t exporteras och att enheten enumereras; vi har
inte sett `PDUModuleConnect` lyckas mot VAS6154A.

### 4.2 J2534-vägen (kan förenkla fas 5)

Samma DLL har 22 J2534-resurser, inklusive `J2534_UDS_CAN1_HS_OBD6_14` och
`J2534_OBD_CAN1_HS_OBD6_14`. Det innebär att VW:s egen stack kan driva vår J2534-adapter för
**VAG-specifika protokoll** (VW2000LP, KWP1281, KW800) som vår egen brygga inte implementerar.

Viktigt för säkerhetskravet: att använda API:t för **läsning** är förenligt med skrivskyddat läge.
API:t innehåller ingen genväg förbi säkerhetsåtkomst; service 0x27/SA2 kräver fortfarande nycklar
och är inget vi implementerar.

### 4.3 Vad som INTE är klarlagt

- Vilka ComParams (timing, CAN-ID, adressering) VW:s stack sätter som standard.
- Om VAS6154A kräver en specifik firmware-version för att acceptera `PDUModuleConnect`.
- Hur ODIS väljer ECU och vilka DIDs som används — det ligger i ODIS datapaket (ODX), inte i DLL:en.
- Ingen dekompilering är gjord: ingen native-dekompilator (Ghidra/IDA) är registrerad i REA. Det
  behövs inte heller för att använda ett standardiserat API.

---

## 5. Nästa verifieringssteg (read-only)

1. Läs `CDF_VW.xml` + `MDF_VW.xml` maskinellt i appen och visa faktiska gränssnitt/protokoll i
   gränssnittsvyn i stället för hårdkodade antaganden.
2. Ett litet probe-program finns nu i `tools/AudiAI.VwDpduProbe` (utanför `AudiAI.App`). Det gör
   `PDUConstruct` → `PDUDestruct` alltid, och `--modules` lägger till `PDUGetModuleIds`. Endast
   uppräkning — ingen `PDUModuleConnect`, ingen `PDUConnect`, ingen biltrafik. Strukturer valideras
   mot `pdu_api.h` innan någon pekare läses (`PDU_IT_MODULE_ID = 0x1600`, max 64 poster).
3. Om steg 2 lyckas: `PDUModuleConnect` mot VAS6154-modulen och verifiera att enheten får IP.
4. Först därefter: `PDUConnect` med protokoll-ID 10 (OBD på CAN) och en enda Mode 01 PID 0x00.
5. Dokumentera varje steg med faktisk utdata; inga antaganden förs in i `AudiAI.Core`.

### Faktisk utdata från proppen (2026-12-09)

Programmet kördes mot den lokala installationen `C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll`:

```
DLL: C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll
PDUConstruct: 0x00000000 (0)
PDUDestruct:   0x00000000 (0)
Ingen anslutning till bil har gjorts. Inga ComLogicalLinks skapades.
```

Med `--modules`:

```
PDUConstruct: 0x00000000 (0)
PDUGetModuleIds: 0x00000050 (80)
Ingen anslutning till bil har gjorts. Inga ComLogicalLinks skapades.
```

`PDUConstruct` lyckades (status 0). `PDUGetModuleIds` svarade med statuskod `0x50`
(`PDU_ERR_INVALID_PARAMETERS`) — VW:s implementation kräver troligen en ansluten modul
(genom `PDUModuleConnect`/`PDUConnect`) innan moduler kan listas, vilket är precis vad
den här read-only proppen inte gör. Ingen krasch, ingen biltrafik, inga
`PDUModuleConnect`- eller `PDUConnect`-anrop.

---

## 6. Källor

- `C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll` (SHA-256 ovan)
- `C:\Program Files\VW_PDUAPI_OS\MDF_VW.xml`, `CDF_VW.xml`
- ISO 22900-2 (MVCI D-PDU API) — standarden som de 29 funktionerna följer
- REA `inspect_native_exports`, `inspect_pe_imports`
