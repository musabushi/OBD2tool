# Lokala referenser från ODIS, VCTool och VCDS

**Skrivskyddad observation 13 december 2026.** Versionsuppgifterna kontrollerades i Windows installationsregistrering och, där de fanns, i körbara filers metadata. Programmen startades inte. Installationsfynd säger något om tillgängliga referenser och gränssnitt, men utgör inga app- eller fordonsprov.

| Lokal installation | Observerat | Användning i planeringen |
|---|---|---|
| ODIS Engineering | 22.0.0 i `C:\Program Files\OE`. VW D-PDU OE 34.0.0 separat. | Referens för dokumenterat VCI-/D-PDU-beteende och begrepp för diagnosdefinitioner. |
| ODIS Service | 26.0.1 i `C:\Program Files\OS`. VW D-PDU OS 34.0.0 separat. | Bekräftar tillgänglig lokal leverantörsmiljö. Använd officiell erWin-information för licens- och behörighetskrav. |
| VCTool | 2.6.1.2 enligt programregistreringen. Lokal VW D-PDU VCTool 34.0.0 x64 med MDF/CDF. | Jämför dokumenterade leverantörsprofiler och ABI. Programversion och D-PDU-version redovisas separat. |
| Ross-Tech VCDS | Installerad release 26.9.0. `VCDS.EXE` anger 26.9.0.3. `Labels` innehöll 1 189 `.lbl` och 1 818 `.clb` på toppnivån. Dessutom finns `UDS_EV` och levererad `AutoScan.txt`. | Befintlig projektsäker användning av okrypterade etiketter på plats. Filtyper och levererad programdokumentation ger planeringsunderlag för katalog, scan och samtida hjälp. |

Den lokala installationsversionen och officiella leverantörskällor kompletterar varandra. Den tidigare Fas 1A-analysen jämförde de tre VW-installationernas MDF och statiska D-PDU-exporter. Underlaget lyfter versionsskillnader och visar hur rätt protokollparametrar kan beläggas. OEM-skydd och åtkomst behandlas genom behöriga leverantörsvägar. [D-PDU-underlaget](dpdu-api-reference.md) · [erWin och ODIS-krav](https://erwin.vwgroup-datahub.com/odis-requirements)

Använd godkända öppna format eller licensierade exportvägar för data som ska ingå i produktens definitioner. Lokalt tillgänglig leverantörsdata hålls utanför Git. Ingen kopiering av OEM-dataset, skyddade etiketter, loggar, användarinställningar eller identitetsuppgifter ingick i planeringen. [Projektets VCDS-etikettmodell](../VCDS-LABEL-DATA.md) · [Databasarkitektur](../architecture/vehicle-ecu-database.md)
