# Fordons- och ECU-databas

## Föreslagen datamodell

Behåll SQLite för lokala definitioner och historik. Ge definitionspaket och verkstadsdata olika livscykler och ägarskap. Börja med logisk separation och separata migreringsgränser. En fysisk databasdelning beslutas först om distribution, backup eller prestanda visar behovet.

| Objekt | Innehåll och nycklar |
|---|---|
| Definitionspaket | Stabilt paket-id, revision, checksumma, käll- och licensreferens, validatorversion samt godkännandestatus. |
| Fordonsprofil | Märke, modellfamilj, plattform, generation och relevanta marknads-, årsmodell- och drivlinevillkor. Tillåt överlappande kandidater. |
| ECU-definition | Roll och varianter med identifieringskriterier, belagda protokoll, tillåtna läsoperationer och versionerad källa. |
| Topologidefinition | Profil, buss, gateway, logisk modul och tillåtna länkar. Spara förväntad topologi åtskild från observerad topologi. |
| Ruttdefinition | ECU-/variant-id, transport, mål och förväntad responsskälla, adressformat och profilversion. Explicit begäran/svarspar. CAN-ID används aldrig som primär fordons- eller ECU-identitet. |
| Signal- och servicedata | Tjänstformat, identifikator, tillämplighetsvillkor, datatyp, längd, skala, enhet, giltighet, operationstyp och källa. |
| Fordonsinstans | Lokal identifierare och observerade identiteter. VIN får vara okänt eller konfliktmarkerat. Dubbletter sammanfogas endast med underlag. |
| Diagnossession och observation | Lokal tid i UTC, fordon, adapter och transportrevision, definitionernas versionsreferenser, miljö, partiella resultat och källhänvisningar. |
| Rapport- och AI-underlag | Fryst sessionsversion, redigerings- och sekretesspolicy, valda observationer, språk och genereringsversion. AI-hypotes lagras med länkar till dessa observationer. |

## Upptäckt och identitet

- Manuell profil, standardiserad fordonsidentifiering och OEM-identitet är separata bevis. En automatisk resolver rankar kandidater från validerade svar och tillåtna identifieringsdata. Visa orsaker, och kräv val vid osäkerhet som påverkar rutten.
- Modellera en förväntad ECU utan svar som en otestad eller ej svarande kandidat beroende på provutfall. Bevara kolliderande eller otillräckliga identifierare som konflikt. En tillsynes känd DTC betyder inte att ECU-varianten är identifierad.
- Startsatsen innehåller inga gissade adresser, DID eller kodningsvärden. Registret används i dag för fem fordonsprofiler. De migreras med källstatus och testtäckning för just de delar som inventerats. [Nuvarande profilregister](../../src/AudiAI.App/Services/VehicleProfileRegistry.cs) · [ECU-adressering](../knowledge-base/ecu-addressing.md)

## Import, proveniens och drift

ODX är en möjlig källa för strukturerade diagnosdefinitioner när licensen tillåter det. VCDS-etiketter är metadata för tolkning och visning. En importerad etikett får varken bli sändrutt eller bevis för stöd. Paket normaliseras, valideras för datatyper och referenser, och provas mot externa testvektorer före aktivering. Okända eller kolliderande poster hamnar i karantän med felorsak. Bevara källformatets revision och rättighetspost. [ASAM ODX](https://www.asam.net/standards/detail/mcd-2-d/) · [Befintlig etikettimport](../VCDS-LABEL-DATA.md) · [Lokala ODIS-, VCTool- och VCDS-referenser](../knowledge-base/local-diagnostic-references.md)

Indexera historik efter sessions-id och tid samt ECU, signal eller DTC där frågemönstret kräver det. Lägg högfrekventa prover i begränsade skrivbatcher, håll tidsserier utanför UI:s hela objektgraf och inför retention per lokal policy. Håll VIN och råa loggar lokalt enligt gällande dataminimering. Historik behöver kunna återöppnas med den definition som användes när observationen skapades. [Nuvarande DbContext](../../src/AudiAI.Storage/AudiAiDbContext.cs) · [Migrering och backfill](migration-strategy.md)
