# J2534 och MongoosePro JLR

**Dokumenterad.** Kontrollera relevant J2534-version mot registrering, leverantörs-DLL och header. I J2534 ISO15765 hanterar drivrutinen nätverkslagrets PCI, segmentering och återsammansättning. Vid normal CAN-adressering innehåller `PASSTHRU_MSG.Data` fyra byte CAN-ID i nätverksbyteordning följt av diagnostikdata. `ExtraDataIndex` anger var eventuell extradata börjar och är lika med `DataSize` när extradata saknas. Lässtatus skiljer ett komplett svar från exempelvis `START_OF_MESSAGE`. Flow control-filtrets mask, mönster och sändar-ID använder kanalens CAN-huvud. [SAE J2534-1, §8 och bilaga A](https://netcult.ch/elmue/HUD%20ECU%20Hacker/J2534%20PassThrough.pdf#page=51) · [Flow control-filter](https://quantexlab.de/de/develop/j2534/pt_start_msgfilt.html)

**Verifierad i kod.** `AudiAI.J2534Host` laddar den valda DLL:en i x86-processen och använder `J2534NativeApi`. Granska kedjan från `PassThruOpen` till `PassThruConnect`, filter, läsning, frånkoppling och stängning. Verifiera arkitektur för både DLL och publicerad värd. Vid partiellt fel ska ett lyckat tidigare steg städas och cache spegla den faktiska installationen. [Värdstart](../../src/AudiAI.J2534Host/Program.cs) · [Native API](../../src/AudiAI.Communication/J2534/J2534NativeApi.cs)

**Verifierad med testdubbel.** Den läsande 11-bitarsvägen överför diagnostikdata i drivrutinens format och tar emot komplett nyttolast från exakt förväntat CAN-ID. Standardvägen för fysisk OBD använder `0x7E0/0x7E8`. Den befintliga bryggans riktade läsväg förutsätter fortfarande ett tillåtet adresspar med offset åtta (`request + 8`). Det förhållandet ska beläggas för varje fordonsprofil som använder vägen. Filter som nekats cachas inte. Om standardfiltret misslyckas försöker värden stänga kanalen och bevarar filtrets felkod. [Regressionstester](../../tests/AudiAI.Tests/J2534/J2534NativeApiTests.cs) · [ECU-adressering](ecu-addressing.md)

**Verifierad i lokal installation (2026-12-13).**

| Egenskap | Värde | Källor |
|----------|-------|--------|
| **DLL** | `monpj432.dll` | PE-exporttabell |
| **Version** | 1.1.16.0 (FileVersion, ProductVersion) | PE-metadata |
| **Arkitektur** | x86 (32-bit) | PE-header |
| **Plats (x86)** | `C:\Program Files (x86)\Drew Technologies, Inc\J2534\MongoosePro JLR\monpj432.dll` | Filsystem |
| **Plats (x64 driver)** | `C:\Program Files\Drew Technologies, Inc\J2534\MongoosePro JLR\` | Filsystem (dtmonpro.sys, monpjaguar.inf/.cat, WdfCoInstaller01009.dll) |
| **Standard J2534-registrering (SAE J2534-1)** | `HKLM\SOFTWARE\WOW6432Node\PassThruSupport.04.04\Drew Technologies Inc. - MongoosePro JLR` | Registry (diagnostik preflight) |
| **Installer-specifik metadata** | `HKLM\SOFTWARE\WOW6432Node\OpenPort 2.0 J2534 Drivers` | Registry (FunctionLibrary-entry, Drew Technologies) |
| **FunctionLibrary** | `monpj432.dll` | Registry |
| **ConfigApplication** | `MPConfigApp.exe` | Registry |
| **DebugServerPath** | `C:\SPX\j2534d.exe` | Registry |
| **Installer** | `J2534_MongoosePro_JLR_x64.msi` | Temp-katalog |
| **Tilläggs-DLLs** | `j2534_loader.dll`, `pthreadVC2.dll` | Installationskatalog |
| **SAE J2534-registrering (standardnyckel)** | **Ej funnen** i `HKLM\SOFTWARE\SAE\J2534` eller `Wow6432Node` | Registry |

**Viktigt:** MongoosePro JLR är registrerad via **Drew Technologies** installer. Nyckeln `PassThruSupport.04.04` är den **standardiserade SAE J2534-1 registreringsplatsen** (inte installer-metadata). Nyckeln `OpenPort 2.0 J2534 Drivers` är Drew Technologies installer-specifik metadata (inte Tactrix) och innehåller FunctionLibrary-entrypunkten `monpj432.dll`. Standard SAE J2534-registrering under `HKLM\SOFTWARE\SAE\J2534` finns **inte** för denna enhet.

**Historisk verifiering:**
- ✅ `PassThruOpen` / `PassThruClose` lyckades (per utvecklingshistorik)
- ❌ Senare loggar: `ERR_DEVICE_NOT_CONNECTED`
- ⚠️ **Obekräftad:** Lyckad kanalöppning och giltigt ECU-svar mot Audi med MongoosePro JLR

**Kända problem i DiagCore:**
1. `request + 8` härdat för svaradress — fungerar ej för alla VAG ECU:er (se `ecu-addressing.md`)
2. Ingen automatisk omkoppling av URID/filter per ECU
3. Session manager kan släppa igenom samtidiga öppningar (se `known-issues.md`)
