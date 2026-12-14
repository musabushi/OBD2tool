# VAS 6154A över USB · nästa verifieringsprov

**Fysiskt verifierat i tidigare DiagCore-prov.** VW OS 34.0.0 x64 öppnade modulen och ISO-TP-länken och accepterade den fysiska URID-tabellen. Ett separat prov nådde `COMM_STARTED` med VW:s funktionella OBD-profil. Båda läsvägarna saknar verifierat `41 00`. Den effektiva CAN-trafiken fastställdes inte. [Fysisk ISO-TP-länk](vas6154-usb-validation-2026-12-13.md) · [VW:s funktionella OBD-profil](vas6154-obd-profile-2026-12-13.md)

**Fysiskt verifierat i ODIS.** ODIS-sessionen identifierade motorstyrdon 01 via KWP2000/TP20, med BSE och SIMOS71 i rapporten. Kopplingen till den äldre DiagCore-körningen märkt BGU är obekräftad. Fordonsägaren behöver jämföra ODIS-rapportens VIN med chassits VIN lokalt, bekräfta vilket fordon som användes i det äldre provet och kontrollera den monterade motorns kod. Dokumentera utfallet utan VIN. [ODIS-underlag och TP 2.0-profil](kwp2000-reference.md) · [T1:s identitetskontroll](../research/T1-PROTOCOL-VALIDATION.md#vehicle-identity)

## Nästa prov på referensfordonet

1. Inhämta uttryckligt tillstånd för VAS 6154A över USB, det parkerade fordonet och en läsande identifiering av ECU 01. Ange separat omfattning om en referenskörning eller trafikfångst behövs. Använd verkstadens rutiner för tändning och spänningsförsörjning. Anslut en VAS och stäng övriga diagnosklienter före DiagCore-körningen. Notera commit, Windows, processbithet, USB-väg, firmware om känd, VW DLL-version och tillhörande MDF. Behåll VIN, serienummer och råtrafik lokalt.
2. Bekräfta ECU 01, aktuell motorvariant och `KWP2000/TP20` mot den befintliga ODIS-referensen. Fastställ före sändning om `1A 9B` hör till den aktuella SIMOS71-varianten med ett matchande leverantörsunderlag eller en uttryckligen godkänd riktad referensläsning. Om den tjänsten förblir obekräftad, stanna efter referenssteget och spara endast belagd profil och nästa öppna fråga. `5A 9B` från en annan ECU räcker inte för variantavkodning.
3. Bygg TP20-proben i Release. Kör den först utan läsflagga. Kontrollera att x64-processen använder VW OS 34.0.0 med dess MDF och att den matchar `VAS6154_TP20_CAN1_HS_OBD6_14`. Sätt `AUDI_PDUAPI_DLL` i provprocessens miljö till den godkända DLL:en om standardvalet skulle välja ett annat paket.

   ```powershell
   rtk dotnet build tools/AudiAI.Tp20Probe/AudiAI.Tp20Probe.csproj -c Release
   rtk dotnet run --project tools/AudiAI.Tp20Probe/AudiAI.Tp20Probe.csproj -c Release --no-build -- KWP2000/TP20
   ```

4. Efter godkänd förkontroll och belagd tjänst, kör högst ett kanalstartsförsök och en identifieringsläsning. Proben kontrollerar modul `READY`, resursens INIT- och URID-värden, lyckad CLL/URID/anslutning, avslutad `STARTCOMM` och länkstatus `COMM_STARTED` före `SENDRECV`. Följ sedan CoP-handle, URID 1, `5A 9B` med data, terminal status och städning. Proben rapporterar datalängd vid framgång och felsteg vid avvikelse. För verifierad ECU-identitet krävs en variantbelagd avkodning som överensstämmer med ODIS-referensen.

   ```powershell
   rtk dotnet run --project tools/AudiAI.Tp20Probe/AudiAI.Tp20Probe.csproj -c Release --no-build -- KWP2000/TP20 --read-ecu-01
   ```

5. Avbryt vid oväntad adapter, fel profil, uteblivet svar, obekräftad källa eller städfel. Registrera första avvikande steg, API-koder, uppmätt tid och slutstatus. Vid en godkänd framgång kan en separat godkänd andra körning från ny process kontrollera att ny modul, ny CLL och motsvarande läsning fungerar efter ren stängning. Registrera faktisk frånkoppling, destruktion av CLL, modulfrånkoppling och API-destruktion via godkänd API-logg om sådan finns.

## Separat ISO-TP-prov

Kvalificera ISO-TP på en dokumenterad fordonsprofil med en fungerande referens för samma emissions-ECU, CAN-par och adresseringsform. Gör först en godkänd Mode 01 PID `00`-referensläsning. Stäng referensklienten och upprepa exakt den belagda begäran med en provvärd som anropar `Vas6154PduSession` direkt och gör en enda läsning utan reservtransport. Repo-verktygen `AudiAI.VwDpduProbe` och `VAS-OBD-II-Test` har andra provvägar. För den tidigare fysiska VW OS-profilen är det DLC 6/14, `ISO_15765_3_on_ISO_15765_2`, `0x7E0/0x7E8` och `01 00`. Förvänta `41 00` med exakt fyra databyte, matchande CoP och URID samt `FINISHED`. Samla separat belägg för TX, eventuell RX, API-filtrering och slutstatus med godkänd loggning eller passiv fångst. En lyckad `PDUStartComPrimitive` visar att API:t accepterade primitivstarten. Om provet avviker, registrera felkoder och städning innan fler PID-frågor övervägs. [D-PDU-referensen](dpdu-api-reference.md) · [Hårdvaruverifiering](hardware-validation.md)
