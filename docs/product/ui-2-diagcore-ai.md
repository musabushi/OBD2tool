# DiagCore AI · UI-2

## Designbeslut

UI-2 bygger vidare på UI-1 men ger arbetsytan en egen identitet: grafitbakgrunder (mörkt `#0C1015`, ljust `#F3F5F8`), behärskade blå/cyan-accenter (`#4C8DFF`/`#2FC6DA` mörkt, `#1F5FBF`/`#0E7490` ljust) och hög densitet utan skräp. Ingen efterliknar VCDS eller ODIS. Samma resursnycklar gäller i båda teman; temabyte i körning målar om via `DynamicResource`, och statuspunkter använder därför `DataTrigger` + `DynamicResource` i stället för konverterare (konverterare målade inte om vid temabyte).

Nya delade resurser i `Themes/`: typografistilar (`Overline`, `Display`, `MetricValue`, `DataValue`, `CaptionStrong`), kortstilar (`PanelCard`, `MetricCard`, `ToolbarCard`, `InsetPanel`, `CardHeaderText`, `CardMetaText`, `CardSectionRule`), `FilterChipStyle`, `LegendDotStyle` och polerad DataGrid-rad. `Converters/BindingProxy.cs` (Freezable) gör lokaliserade kolumnrubriker i `DataGridTextColumn` möjliga. Alla nya strängar finns i både `Strings.resx` (sv) och `Strings.en.resx` (en) med samma nycklar; `LocalizationService` delas nu via DI till samtliga berörda ViewModels och uppdaterar texter vid språkbyte.

## Data som visas (per sida)

| Sida | Källa och visningsregel |
|---|---|
| Översikt (Dashboard) | Evidenskedja `Verifierad/Väntande/Blokerad/Ej körd` från profil, öppen session, senaste Auto Scan och senaste läsning. Batteri visas med explicit tillstånd (`Ej tillgängligt` när ingen läsning finns). AI-bedömning märks som bedömning. |
| Fordonsinformation | All identitet från appens profil och märks "ej verifierad mot fordon". VIN visas som "Inte läst från fordon" när profilen saknar VIN. Sensorkatalogen är definitionsdata: stöd visas alltid som "Ej verifierat". Inga värden läses på sidan. |
| Auto Scan | Tillstånd `Idle/Ready/Scanning/Completed/Cancelled/Failed` med lokaliserade etiketter. Filter `Alla/Svarade/Fel/Svarar ej` + sök via `ICollectionView`. Sammanfattning: svarande, utan svar, med fel, ej skannade. `VerifiedDtcCount` är null vid misslyckad DTC-läsning och då visas aldrig någon siffra. |
| Styrenheter | Sektionen "Styrenheter" hämtar kommunikationsstatus från `AutoScanViewModel.LastResult` (senaste körning, med tidpunkt). Utan körning visas katalogen tydligt märkt "Ej skannad / katalogadress (ej verifierad)". Etikettkatalogen finns kvar som sekundär vy. Inga nya navigationssidor; sidantalet är fortfarande 22. |
| Felkoder | Läsningstillstånd `Ej läst/Läser/Läst/Misslyckad/Avbruten`, filter efter DTC-status, sök, sammanfattning. Allvarlighet härleds enbart från `DtcStatus` (lagrad/väntande/permanent); ingen allvarlighet fabriceras. UDS-status (t.ex. `requestOutOfRange`) visas rått. |
| Livedata | Tile-vägg med värde, enhet och status (`Live/Stöds ej/Fel/Frånkopplad`). Diagrammet byggs enbart av riktiga live-punkter. Om alla sensorer är `Disconnected` (t.ex. ingen session) visas sidan som "Frånkopplad", inte som sensor-fel. Värden formateras med aktiv kultur (t.ex. `714,75`). |

Inga fordonsdata, ECU-svar, DTC:er eller mätvärden fabriceras någonstans; simulator/testdubbar används i tester och ingen fysisk hårdvara har rörts.

## Ändrade filer

| Sökväg | Ändrade eller skapade filer |
|---|---|
| `src/AudiAI.App/` | `App.xaml.cs` (DI med delad `LocalizationService`) |
| `src/AudiAI.App/Converters/` | `BindingProxy.cs` (ny) |
| `src/AudiAI.App/Resources/` | `Strings.resx`, `Strings.en.resx` (nya sv/en-nycklar, paritet kontrollerad) |
| `src/AudiAI.App/Themes/` | `Colors.xaml`, `Colors.Light.xaml`, `Cards.xaml`, `Controls.xaml`, `Typography.xaml` |
| `src/AudiAI.App/ViewModels/` | `AutoScanViewModel.cs`, `DashboardViewModel.cs`, `DiagnosticsViewModel.cs`, `LiveDataViewModel.cs`, `LiveSensorTile.cs`, `MainViewModel.cs`, `VagCatalogViewModel.cs`, `VehicleViewModel.cs` |
| `src/AudiAI.App/Views/` | `AutoScanView.xaml`, `ControlUnitsView.xaml`, `DashboardView.xaml`, `FaultCodesView.xaml`, `LiveDataView.xaml`, `VehicleView.xaml` |
| `tests/AudiAI.Tests/` | `ViewXamlTests.cs` (temafärger + frivillig skärmdump-hook via `DIAGCORE_UI1_CAPTURE_DIR`), `LiveDataViewModelTests.cs` (nytt fall: attach-fel → Frånkopplad) |
| `docs/` | `product/ui-2-diagcore-ai.md` (denna fil) |

Diagnostiklagren (`AudiAI.Communication` med flera) är oförändrade i slutläget. Ett tillfälligt försök att fånga attach-fel i `LiveDataService` återställdes; i stället hanterar `LiveDataViewModel.RefreshAsync` undantag från tjänsten som `Disconnected` (per-sensor-fel kommer redan som `Error`-läsningar, så ett undantag kan bara betyda att ingen session kunde nås).

## Verifiering

- Release-bygge av `AudiAIDiagnostic.sln`: 0 fel, 0 varningar.
- `dotnet test tests/AudiAI.Tests -c Release`: **523 passerade, 0 fel** (var 522 före UI-2; nytt test för attach-fel → Frånkopplad i `LiveDataViewModelTests`).
- `ViewXamlTests` laddar verkliga resurser och verifierar temafärger i båda teman (`(12,16,21)` mörkt, `(243,245,248)` ljust) samt att alla 22 sidor finns.
- Skärmdumpar av de sex omarbetade sidorna i mörkt och ljust tema togs via testhooken och granskades manuellt (14 PNG i `DIAGCORE_UI1_CAPTURE_DIR`, ej i repo): inga kraschade bindningar, ingen avklippt text; tabellrubriker lokaliseras via `BindingProxy`.
- `git diff --check` passerar (endast LF/CRLF-meddelanden). Gren `diagcore-application`, inga commits/pushar.

## Kvarvarande begränsningar

- Sensorernas `Source`-text (t.ex. "OBD-II Mode 01 (stöd ej verifierat), PID 0x0C") är hårdkodad svenska i `AudiAI.Vehicle/ObdSensorCatalogue.cs` och följer inte språkbytet; en lokaliseringsnyckel per sensor vore nästa steg i Core.
- Skärmdumparna genereras av testhooken, inte av en riktig skrivbords-session med DPI-växling; verklig DPI-flytt mellan skärmar är fortfarande oprövat.
- Windows High Contrast och äldre vyer utanför de sex omarbetade sidorna ligger kvar från UI-1-fasen.
- Live-diagrammet visar endast den valda sensorns historik; jämförelse av flera sensorer samtidigt är inte med.
