# Produktvision

Skapa ett professionellt Windowsverktyg för att identifiera ett fordon, avgöra vilka styrenheter som kan nås och hjälpa användaren att gå från mätning till välgrundad felsökningsåtgärd. Produktens målmarknad omfattar Audi, Volkswagen, Škoda, SEAT, CUPRA och Volkswagen Transportbilar över flera generationer. Stödytan växer genom dokumenterade och verifierade fordons- och adapterprofiler.

## Målgrupp och position

| Användare | Typisk uppgift | Värde |
|---|---|---|
| Oberoende verkstad | Identifiera fordon och styrenheter, jämföra före och efter åtgärd | Jämförbara rapporter och spårbara mätvärden |
| Diagnostekniker | Bedöma partiella svar, logga signaler och verifiera en hypotes | Synliga källor, felstatus och osäkerhet |
| Avancerad fordonsägare | Läsa felkoder och förstå nästa kontroll | Guidat arbetsflöde med tydliga gränser |

Använd VCDS som funktionsreferens för VAG-specifika arbetsflöden och delar av ODIS som referens för identifiering, topologi och guidad diagnostik. Produkten utvecklar ett eget gränssnitt och en egen identitet. Märkesnamn beskriver fordonstäckning. [Ross-Tech, styrenhetsdiagnostik](https://www.ross-tech.com/vcds/tour/open_screen.html) · [Volkswagen Group, erWin](https://www.vwgroup-datahub.com/erwininfo)

## Produktprinciper

- Visa vad som faktiskt observerades, varifrån och när. En tom fellista får visas som resultat först när avsedd ECU-läsning har lyckats.
- Låt adapter, transport och protokoll bytas oberoende av diagnostikens användarflöde. Visa exakt vilken kombination som används.
- Gör läsning till det normala flödet. Framtida tillståndsändringar har separata kommandon, behörighet, granskning och verifiering.
- Låt AI förklara belägg, föreslå kontroller och redovisa alternativa hypoteser. Diagnostikmotorn äger data och kontrollflöde. Lokal diagnostik och rapportering fungerar utan en AI-leverantör.
- Behandla A3 8P/BGU som ett provobjekt i en växande testportfölj. Fordonsidentitet och ECU-topologi drivs av versionerade definitioner.

## Framgångsmått

| Mått | Första släppgrind |
|---|---|
| Tillförlitlighet | 0 falska lyckade diagnoser i godkänd regressionsmatris för fel ECU, transportfel och partiella svar |
| Spårbarhet | Varje publicerat fysiskt stöd har en reproducerbar testpost med adapter, API, fordonsprofil och funktion |
| Produktbredd | Bred läsrelease kräver flera oberoende fordonsgenerationer och mer än ett märke i verifieringsmatrisen. Övriga profiler behåller sin faktiska bevisstatus. |
| Arbetsflöde | Samma session kan återöppnas i historik och exporteras med samma resultatstatus och källor |
| Användbarhet | Primärt flöde fungerar med tangentbord, sv/en och båda teman vid godkända fönsterstorlekar |

Mät prestanda och handhavande mot den godkända baslinjen innan tidsmål för en verkstad publiceras. [Produktkrav](prd.md) · [Utvecklingsplan](development-roadmap.md)
