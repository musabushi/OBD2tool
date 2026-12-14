# VAS 6154A över USB · nästa verifieringsprov

**Fysiskt verifierat i tidigare DiagCore-prov.** VW OS 34.0.0 x64 öppnade modulen och ISO-TP-länken och accepterade den fysiska URID-tabellen. Ett separat prov nådde `COMM_STARTED` med VW:s funktionella OBD-profil. Båda läsvägarna saknar verifierat `41 00`. Den effektiva CAN-trafiken fastställdes inte. [Fysisk ISO-TP-länk](vas6154-usb-validation-2026-12-13.md) · [VW:s funktionella OBD-profil](vas6154-obd-profile-2026-12-13.md)

**Fysiskt verifierat i ODIS.** ODIS-sessionen identifierade motorstyrdon 01 via KWP2000/TP20, med BSE och SIMOS71 i rapporten. Kopplingen till den äldre DiagCore-körningen märkt BGU är obekräftad. Fordonsägaren behöver jämföra ODIS-rapportens VIN med chassits VIN lokalt, bekräfta vilket fordon som användes i det äldre provet och kontrollera den monterade motorns kod. Dokumentera utfallet utan VIN. [ODIS-underlag och TP 2.0-profil](kwp2000-reference.md) · [T1:s identitetskontroll](../research/T1-PROTOCOL-VALIDATION.md#vehicle-identity)

## Verktyg och första provbeslut

| Verktyg | Förkontroll före godkännande | Första godkända fordonssteg |
|---|---|---|
| `VAS-OBD-II-Test` | `--help` visar D-PDU-syntaxen utan DLL-laddning. Kör aldrig utan argument som förkontroll. Det startar den äldre TCP-vägen. | `--dpdu-read` med verifierad DLL och ett belagt fysiskt CAN-par. Första körningen begränsas till `01 00`. |
| `AudiAI.Tp20Probe` | `KWP2000/TP20` utan läsflaggan kontrollerar endast installerad filversion och MDF. | `--read-ecu-01` först efter tillstånd för kanalstart och en variantbelagd identifieringsläsning. |
| `AudiAI.VwDpduProbe`, `OBD-II-Test` och den äldre VAS TCP-vägen | Separata provverktyg. | Använd den valda D-PDU-vägen ovan för bevis om den uppdaterade sessionen. |

Bekräfta att endast den avsedda adaptern kan väljas och att USB är den använda anslutningen innan en fysisk körning startas. När fordonsidentiteten eller rutten är oklar räcker den skrivskyddade förkontrollen.

## TP2.0 med dokumenterad ECU-variant

1. Inhämta uttryckligt tillstånd för VAS 6154A över USB, det parkerade fordonet och en läsande identifiering av ECU 01. Ange separat omfattning om en referenskörning eller trafikfångst behövs. Använd verkstadens rutiner för tändning och spänningsförsörjning. Anslut en VAS och stäng övriga diagnosklienter före DiagCore-körningen. Notera commit, Windows, processbithet, USB-väg, firmware om känd, VW DLL-version och tillhörande MDF. Behåll VIN, serienummer och råtrafik lokalt.
2. Bekräfta ECU 01, aktuell motorvariant och `KWP2000/TP20` mot den befintliga ODIS-referensen. Fastställ före sändning om `1A 9B` hör till den aktuella SIMOS71-varianten med ett matchande leverantörsunderlag eller en uttryckligen godkänd riktad referensläsning. Om den tjänsten förblir obekräftad, stanna efter referenssteget och spara endast belagd profil och nästa öppna fråga. `5A 9B` från en annan ECU räcker inte för variantavkodning.
3. Bygg TP20-proben i Release. Kör den först utan läsflagga. Kontrollera att x64-processen använder VW OS 34.0.0 med dess MDF och att den matchar `VAS6154_TP20_CAN1_HS_OBD6_14`. Sätt `AUDI_PDUAPI_DLL` i provprocessens miljö till den godkända DLL:en om standardvalet skulle välja ett annat paket.

   ```powershell
   rtk dotnet build tools/AudiAI.Tp20Probe/AudiAI.Tp20Probe.csproj -c Release
   rtk dotnet run --project tools/AudiAI.Tp20Probe/AudiAI.Tp20Probe.csproj -c Release --no-build -- KWP2000/TP20
   ```

4. Efter godkänd förkontroll och belagd tjänst, kör högst ett kanalstartsförsök och en identifieringsläsning. Proben kontrollerar modul `READY`, frågar efter den exakta TP2.0-resursen på vald modul och avvisar tomma eller tvetydiga svar. Därefter kontrolleras resursens INIT- och URID-värden, lyckad CLL/URID/anslutning, avslutad `STARTCOMM` och länkstatus `COMM_STARTED` före `SENDRECV`. Följ sedan CoP-handle, URID 1, `5A 9B` med data, terminal status och städning. Proben rapporterar datalängd vid framgång och felsteg vid avvikelse. För verifierad ECU-identitet krävs en variantbelagd avkodning som överensstämmer med ODIS-referensen.

   ```powershell
   rtk dotnet run --project tools/AudiAI.Tp20Probe/AudiAI.Tp20Probe.csproj -c Release --no-build -- KWP2000/TP20 --read-ecu-01
   ```

5. Avbryt vid oväntad adapter, fel profil, uteblivet svar, obekräftad källa eller städfel. Registrera första avvikande steg, API-koder, uppmätt tid och slutstatus. Vid en godkänd framgång kan en separat godkänd andra körning från ny process kontrollera att ny modul, ny CLL och motsvarande läsning fungerar efter ren stängning. Registrera faktisk frånkoppling, destruktion av CLL, modulfrånkoppling och API-destruktion via godkänd API-logg om sådan finns.

## Generisk OBD-II på en fysisk ISO-TP-länk

1. Bekräfta fordonsidentiteten och inhämta godkännande för en fysisk OBD-läsning med VAS 6154A över USB. Kräv en fungerande referens för samma emissions-ECU, buss, pinnar och båda CAN-ID:n. Tillstånd och referens för TP2.0 räcker endast för TP2.0-spåret. Kontrollera även att vald drivrutinsprofil och dess eventuella bakgrundstrafik omfattas av provet.
2. Dokumentera commit, processbithet, VW DLL/MDF och de belagda adressvärdena. Anslut en VAS och stäng övriga klienter. Bygg i Release. Följande exempel gäller **endast** om den fysiska normaladresserade rutten har bekräftats som `7E0/7E8` på DLC 6/14. Ange annars det belagda paret inom samma adresseringsform. Flaggan `--dpdu-read` krävs för den direkta D-PDU-vägen.

   ```powershell
   $diagDll = 'C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll'
   rtk dotnet build AudiAIDiagnostic.sln -c Release
   rtk dotnet run --project tools/VAS-OBD-II-Test/VAS-OBD-II-Test.csproj -c Release --no-build -- --dpdu-read $diagDll 7E0 7E8
   ```

3. Den första körningen skickar en enda `01 00` från den uttryckligen valda fysiska OBD-rutten. Följ adapter-/modullistan, `PDUModuleConnect`, `READY`, `PDUGetResourceIds`, CLL, URID-tabell och `PDUConnect` i ordning. Endast en matchande runtime-resurs accepteras. Därefter krävs `41 00`, exakt fyra stödbitmapbyte, matchande CoP och URID samt `FINISHED`. Primitivstart och öppen länk redovisas som egna steg. Samla TX/RX-bevis endast med särskilt godkänd loggning eller passiv fångst.
4. Efter lyckad och korrelerad `01 00`, samt tillstånd för de ytterligare läsningarna, använd samma kommando med `--checks` sist. Verktyget läser stödbitmap igen, varvtal om PID `0C` stöds, och VIN om Mode 09 rapporterar stöd för PID `02`. Det följer sedan med bekräftade och väntande DTC (`03` och `07`, utan PID-byte) samt två upprepningar av `01 00`. Ett korrelerat `43 00` eller `47 00` är ett giltigt tomt DTC-resultat. VIN-format kontrolleras utan att VIN skrivs ut. Första oförklarade avvikelse avslutar körningen.
5. Följ städningen från CLL till API och upprepa den första, avgränsade körningen i en ny process för att kontrollera återanslutningen. Vid timeout eller avbrott, registrera retur från `PDUCancelComPrimitive`, den egna CoP:ns terminalstatus om den kunde observeras, och om länken stängdes. Ett städfel eller obekräftat tillstånd stoppar fortsättningen.

Registrera native-returkoder, separat ECU-status och uppmätt tid. Håll adapter upptäckt, modul ansluten, CLL ansluten, verifierad ECU, simulerat svar, saknat stöd, timeout samt transport- och valideringsfel åtskilda. Inga DiagCore-svar på fordonsnivå är verifierade av offlineproven. [D-PDU-referensen](dpdu-api-reference.md) · [Hårdvaruverifiering](hardware-validation.md)
