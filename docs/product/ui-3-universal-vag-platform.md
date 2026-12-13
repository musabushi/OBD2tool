# DiagCore AI · UI-3 Universal VAG Diagnostic Platform

Startläget har ingen vald fordonsprofil. Den ordinarie WPF-mallen visar samma fordonsväljare från sidomenyn och från översiktens knappar. Det manuella valet fungerar frånkopplat. Katalogen har fem profiler från fyra märken, grupperade efter tillverkare. Varje post har ett uttryckligt, stabilt ID. Motorbeteckningar kan förekomma i flera poster.

## Fordonsidentifiering

1. Användaren öppnar en session i gränssnittsvyn. Fordonsväljaren accepterar bara den aktuella öppna sessionen.
2. En exponerad, dokumenterad UDS-rutt används först för VIN-läsningen. Vid uteblivet giltigt VIN används den befintliga OBD-II VIN-avkodaren på samma redan öppnade session. Väljaren öppnar aldrig ett gränssnitt eller en transport.
3. En katalogpost med dokumenterat exakt VIN kan matchas direkt. I den förifyllda katalogen finns en källbelagd modellkandidat för Audi A3 8P, årsmodell 2007. Regeln använder WAU, modellposition 7–8 och årsposition 10 enligt Audis inskickade VIN-underlag. Den styrker modellfamilj och år. Motor och konfiguration kräver separat bekräftelse. Övriga profiler kan fortfarande väljas manuellt. [Audis VIN-underlag](https://static.nhtsa.gov/nhtsa/downloads/MfrMail/ORG10540.pdf#page=1)
4. Om flera profiler matchar visas samtliga kandidater. Vid okänd profil visas VIN-observationen utan att ett val görs. Vid bekräftelse bevaras VIN, metod, sessions-ID, gränssnitt och simulatorursprung i den aktuella arbetsytan.

## Diagnostikens underlag

Översikt, Auto Scan, styrenheter, felkoder, livedata och AI använder den aktuella fordonsprofilens och sessionens livslängd. Ett byte ogiltigförklarar tidigare data och avbryter arbete där den underliggande tjänsten tar en avbrottssignal. Sena svar får inte ersätta data för den nya kontexten. Rapporter sparade av en tidigare skanning finns kvar som historiska resultat. Simulatorkällan syns i sessionsstatus och bevaras i skannings- och identitetsunderlag. En bekräftad katalogprofil styrker ingen fysisk kommunikation.

Felkodsläsning i arbetsytan använder en dokumenterad rutt från aktuell session. Versionsbundna rutter för ytterligare styrenheter, transportens egen frånkopplingssignal och kvalificering på fysisk utrustning hör till diagnostikarbetsytan. Vid bortfall som upptäcks av appens befintliga periodiska kontroll uppdateras arbetsytan när bortfallet observeras.

## Verifiering

Arbetsytans baslinje vid `2728f78` hade 524 upptäckbara huvudtestfall. Den aktuella leveransen lägger till 23 nya regressionstester för fordonsval, sessionsbundna resultat, ogiltig VIN, identifieringstimeout, avbrytning, sessionsbyte och nollprofil vid start, vilket ger 547 godkända fall totalt.

Release-bygget av lösningen gav 0 varningar och 0 fel. Alla 547 tester godkändes (524 befintliga + 23 nya). Värdprojektet rapporterade 2 godkända testmetoder i x64-miljön. De villkorade grenarna för den publicerade bridge-processen, den publicerade J2534-processen och x86-körningen verifierades inte i denna körning. De svenska och engelska resursfilerna innehöll vardera 569 unika nycklar.

Det körda Release-programmet visade tom profil vid start (Ingen fordonsprofil vald). Identifieringsfliken visade krav på öppen session ("Öppna en diagnostiksession för att identifiera fordonet"). Sökningen efter "Golf" gav en katalogpost (VW Golf 1K/APF) som kunde väljas med arbetsytan frånkopplad. Samma flöde kontrollerades i mörkt och ljust tema samt på svenska och engelska. Ingen verifiering med fysiskt fordon utfördes.

Det byggda programmet kan köras med `--offline` för verifiering av gränssnittet utan hårdvaruupptäckt. Miljövariabeln `DIAGCORE_DATA_DIRECTORY` låter den processen använda en separat katalog för inställningar, SQLite och appens logg. Båda valen är frivilliga vid ordinarie drift.
