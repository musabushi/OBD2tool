# Migreringsstrategi

## Motivering

Dagens centrala problem ligger i hårdkodade antaganden, korskoppling mellan användarflöde och transport samt otillräcklig skillnad mellan förmåga, anslutning och observerat svar. En modulär övergång gör att fungerande delar behåller sina ingångar medan nya kontrakt införs. WPF, MVVM, SQLite, dokumenterad Fas 1A-kod, simulator, avkodare, AI-regler och befintliga testdubblar återanvänds där respektive beteende är korrekt.

| Steg | Förändring | Regression och återställning |
|---|---|---|
| M0. Frys baslinjen | Dokumentera kodrevision, arbetskopians ändringar, den verkliga testkörningen och fysisk bevisnivå. Separera Fas 0/1A från kommande migration. | Kör strukturella kontroller för appens normala ingångar och isolera testarnas utdata. Ändringar ska kunna granskas som separata Git-diffar. |
| M1. Förbered kontrakt | Lägg till en kompatibilitetsfasad vid `IDiagnosticSession` och nuvarande upptäckt. Inför explicit sessions-id, effektiva kapabiliteter och struktur för svarsursprung internt. | Kör gamla och nya läsresultat mot samma simulator och sanerade replay-fixtures. Samma fysiska anrop får inte dubblas för att jämföra vägar. |
| M2. Migrera en transport i taget | VAS först, med befintlig URID-primitiv. J2534 flyttar när API-inramning och värd är rättade. Exponera godkända profiler genom adapterkontraktet. | Ändra flagga eller provider för den aktuella installationsmiljön vid responsproblem. Återgång är till senaste verifierade läsväg eller offline. Kända osäkra äldre sändvägar får ingen fallback. |
| M3. Introducera definitionspaket | Importera källbelagda delar av de fem profilerna. Tilldela stabila id:n och registrera ursprung för äldre poster. Inför en läsfasad för definitioner innan det gamla registret fasas ut. | Jämför manuellt profilval, identitetskonflikter, gammal instrumentation och korrekt okänt stödläge. Testa paketrollback. |
| M4. Migrera historik och vyer | Lägg till kompatibel schemamigrering och sessionsread-model. Flytta en komplett WPF-resa i taget. Återanvänd användarens data och uppgraderade teman. | Verifiera backup, migration, omstart, radantal och jämförelse av äldre rapporter. Avbryt om data kräver påhittad proveniens. Separat rollback för presentation respektive schema. |
| M5. Rensa ersatta vägar | Ta bort mogen dubbel kod först när normala anropare använder verifierade kontrakt. Flytta dokumentation och stödmatrix till aktiv modell. | Verifiera bygg, test och publicering på rena miljöer och visa vilken kompatibilitetskrok som kan fasas ut. |

## Dataset och profiler

- Migrera SQLite additivt först. Lägg till nullable eller explicita ursprungsvärden för äldre poster. Backfill måste vara idempotent och skilja okänt från verifierat. Spara osäkra rader som historiska.
- Säkerhetskopiera före ny schema- eller paketversion i drift. Prova fram- och återgång på en kopia. En äldre binär får inte öppna en schemafamilj den saknar stöd för. Vid inkompatibel schemaåterställning används en verifierad backup och dokumenterad export av nya sessioner.
- Behåll aktiverat definitionspakets revision i varje session. Ett nytt paket påverkar nya sessioner och får inte tyst ändra historisk tolkning. Omhistorisk omtolkning dokumenteras som ett nytt härlett resultat.
- Använd adapter- eller arbetsyteflaggor för inkrementell migrering endast så länge en jämförelse eller återställning behöver dem. Logga vilken väg som är aktiv. Arkitekturbeslut som kräver större ersättning dokumenterar skäl, migreringsväg, rollback och mätbara regressionsgrindar före kod.

[Nuvarande kodkarta](../../AGENTS.md#kodkarta-och-standard) · [Utvecklingsfaser](../product/development-roadmap.md) · [Databasarkitektur](vehicle-ecu-database.md)
