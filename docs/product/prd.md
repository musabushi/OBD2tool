# Produktkrav

## Leveransomfattning

**Första läsrelease:** adapterval, identifiering med bevisnivå, profilbaserad ECU-karta, läsande Auto Scan, DTC, Live Data, Freeze Frame och ECU ID där stöd finns. Diagnoshistorik, PDF och lokal guidad felsökning släpps när respektive vertikalt arbetsflöde är verifierat. Advanced Measuring Values kräver separat verifierade definitioner. Stöd offentliggörs per kombination, med visningsbara begränsningar.

| ID | Krav | Godkännandekriterium |
|---|---|---|
| DIAG-01 | Upptäck adapter och kapabiliteter | Drivrutin, adapter, transport och ECU verifieras i separata steg. Uteblivet svar eller oläsbar DLL kan aldrig ge statusen verifierad ECU. |
| DIAG-02 | Identifiera fordon eller be om profilval | Lästa identiteter och profilkandidater visas med källa. Vid konflikt, saknad VIN eller otillräcklig data förblir identiteten partiell. Användarval sparas som manuellt. |
| DIAG-03 | Upptäck ECU och visa ECU-topologi | Skilj förväntad nod, observerad nod och otestad nod. Visa tunnel eller gatewaylänk bara med källa. Alla protokollval har en profilgrundad anledning. |
| DIAG-04 | Läsande och avbrytbar Auto Scan | Skanningen använder vald session och en avgränsad plan. En DTC-läsning som fallerar för en nåbar ECU visas som partiell. Cancellation sparar delresultatet och stoppar fortsatt planering av anrop. |
| DIAG-05 | Läs DTC, Freeze Frame och ECU ID | Visa ursprung, formatfamilj, kod/status och avkodningskälla. Läsande DTC-funktioner hålls separata från rensning. Freeze Frame knyts till korrekt bildruta och DTC när det finns belägg. |
| DIAG-06 | Live Data och Advanced Measuring Values | Generiska värden och OEM-mätdefinitioner har typ, enhet, signaldefinition och tid. Grafen markerar datagap och källbyten. Saknat stöd ger inget numeriskt reservvärde. |
| DIAG-07 | Historik och PDF | Visa och exportera fryst sessionsunderlag med valda källor, utförda steg och ofullständiga resultat. Datum, enheter och texter följer valt språk. |
| DIAG-08 | AI-baserad guidad felsökning | Varje rekommendation pekar på observation eller märks som hypotes. Lokal regelväg fungerar vid nätverksfel. Extern AI är frivillig per godkänd policy och får endast sanerade uppgifter. |
| DIAG-09 | Lokaliserad och tillgänglig desktop | Navigering, status, tabeller, grafer och kritiska meddelanden har sv/en, mörkt/ljust tema och tangentbordsstöd. Se [designsystemet](ui-ux-design-system.md). |
| DIAG-10 | Verifiering och uppföljning | Användaren kan följa resultat till paketversion, fordonsprofil, transport, bevisnivå och testpost. Förändrad miljö kan sänka aktuell status utan att äldre historik skrivs om. |
| DIAG-11 | Begränsade avancerade åtgärder | Coding, Adaptation, Basic Settings, Output Tests, serviceåtgärder och eventuell DTC-rensning är separata framtida leveranser. Varje åtgärd har auktorisation, tydliga förvillkor, uttrycklig bekräftelse och revisionsspår. |

## Drift, prestanda och fel

- Spara läsresultat i samma format från fysisk session, simulerad session eller replay, med miljön obligatorisk och tydlig i UI/PDF. Resultat från olika miljöer blandas inte i en verkstadsrapport.
- Respons under lång scan och högfrekvent polling är ett acceptanskrav. Begränsa grafbuffertar och I/O-köer. Mät p95 för UI-uppdatering och avbrott på en maskin med referenskonfiguration innan produktgränsvärden låses.
- Efter ett kanal- eller värdfel spärras ny kommunikation på den sessionen tills den återupprättats. Läsning och lagring tolererar avbrott utan att historiken visar en ofullständig session som slutförd.
- Lokala installationsförutsättningar, vilken bithet och vilka signerade drivrutiner som krävs dokumenteras per adapter. Reservera ingången för legitim SFD till en separat behörighetsleverans. Automatisk ECU-programmering, firmwareuppdatering och kringgång av åtkomstkontroller ligger utanför produktprogrammet.

[Beviskrav och testnivåer](../architecture/testing-validation-strategy.md) · [Kompatibilitetsmatris](../architecture/hardware-compatibility.md)
