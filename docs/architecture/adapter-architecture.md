# Adapterarkitektur

## Kontrakt och registrering

| Roll | Kontrakt i målbilden | Avgränsning |
|---|---|---|
| Provider | `DiscoverAsync`, `DescribeAsync` | Inventera installation, enhet och uppgivna förmågor. Upptäckt skickar ingen fordonsbegäran. |
| Fabrik | `OpenAsync(selection, linkSpec, policy, cancellation)` | Skapar adapter/kanal med explicit ABI, transport och profil. |
| Aktiv länk | `ExchangeAsync(request, deadline, cancellation)`, `CloseAsync` | Äger kanal/CLL och håller operationsresultat samt leverantörskoder korrelerade. |
| Capability resolve | `Evaluate(operation, context)` | Returnerar effektivt tillstånd, förklaring och evidens. |
| Simulator/replay | Samma logiska gräns som aktuell provider eller protokoll | Svar med tydligt artificiellt ursprung. Fysisk sändväg saknas. |

En adapterregistrering identifierar provider, enhetsmodell, driver/DLL-version, firmware där det finns underlag, processarkitektur, anslutningstyp, API-revision, råram- eller payload-gräns, protokoll, ramar, filter, spänningskällor och samtidighetsgränser. En kapabilitet har separata dimensioner för kodläge, testmiljö och fungerande anslutning i den aktuella sessionen. En blockerad funktion förklarar vilket förvillkor som saknas. [Hårdvarumatris](hardware-compatibility.md)

## Prioriterade providerfamiljer

| Provider | Införande | Kontroll före användning |
|---|---|---|
| VW D-PDU för VAS 6154/6154A | Återanvänd Fas 1A:s URID-väg bakom providerkontraktet. Börja med den förberedda USB-kombinationen. | Sökväg, DLL-/API-version där tillgängligt, PE-arkitektur, motsvarande MDF, modul, resurs och öppen länk. Om leverantören rapporterar ytterligare länkar registreras de som kandidater. |
| MongoosePro JLR och generisk J2534 | Återanvänd värdadapter och extern host, med explicit val av registervy och arkitektur. | Verifierad laddning, ABI, kanal, filter, payload-layout och korrekt svarsursprung. Anta varken CAN FD, legacy-stöd eller VAG-täckning från J2534-märkning. |
| Övrig D-PDU | Återanvänd anropsmodell efter leverantörsprofil. Adaptertyp, MDF och resursschema är leverantörsspecifika. | Exporter, ABI, objekt-id:n, ägarskap och belagd resurs för aktuell kombination. |
| ELM327, OBDLink, KKL, VAS 5054A och direkt DoIP | Separata framtida providerprofiler och kvalificeringsprov. | Använd respektive transport- eller leverantörskontrakt. [Hårdvarumatris](hardware-compatibility.md) |

## Drift och isolering

- J2534 ISO15765 och J2534 rå CAN får olika länkspecifikationer. Förarens ISO-TP-inramning bevaras på payload-vägen. Projektet hanterar egen segmentering bara där transportspecifikationen ger appen det ansvaret. [J2534-referens](../knowledge-base/j2534-reference.md)
- Isolera sköra eller bithetsbundna native-DLL:er i en versionsmatchad host. Utvärdera D-PDU-processisolering när blockerande native-anrop är ett belagt problem. Mät overhead och avbrottsflöde i pilot, med tidigare Fas 1A-väg som jämförelse. Ett okänt utfall kräver ny session och saknar automatisk återspelning av operationen.
- Versionera IPC, gränssätt köer och meddelanden, kontrollera sessions-id och orderföljd. När en värd stängs eller fastnar försvinner länkkapabiliteten. Spåra felsteg och återställning utan att logga hemligheter eller fulla fordonsidentifierare.
- Logga anslutningens ursprung. En lyckad fallback kan upplysa om tillgänglig alternativ väg. Varje byte av aktiv adapter eller transport har eget synligt val och egen verifiering. [D-PDU API](https://www.iso.org/standard/78387.html) · [Volkswagens krav för ODIS och VCI](https://erwin.vwgroup-datahub.com/odis-requirements)
