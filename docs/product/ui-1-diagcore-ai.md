# DiagCore AI · UI-1

## Designbeslut

DiagCore AI har en grupperad sidomeny, ett kompakt ikonläge, en topprad för fordon och anslutning samt en statusrad för adapter, session, spänningskälla, protokoll och logg. Det mörka temat följer briefens blå och cyan accent över mörka ytor. Det ljusa temat använder samma resursnycklar och anpassar kontrasten för status och text. Tema och språk sparas i appens befintliga inställningsfil. Språkvalet omfattar den nya arbetsytan och dess navigation.

WPF UI erbjuder Fluent-inspirerade kontroller, temahantering och navigation som ett separat NuGet-paket. UI-1 använder WPF:s resursordböcker och befintliga kommandon. Det räcker för fönsterskal, knappar, tabeller, status och temabyte utan att införa en ny komponentkedja. [WPF UI](https://github.com/lepoco/wpfui) · [WPF DynamicResource](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/dynamicresource-markup-extension)

## Data som visas

| Fält | Källa och visningsregel |
|---|---|
| Vald fordonsprofil | Appens befintliga profilregister. Tillverkare, modell, motor, årsmodell och dokumenterad plattform hämtas från profilen. Ett profil-VIN visas i ett separat fält. |
| Adapter och session | Öppnad session genom befintlig sessionshanterare. Installerad drivrutin räknas aldrig som aktiv session. Flera öppna sessioner visas som ett separat tillstånd. |
| Protokoll | Visas som ej bekräftat tills sessionskontraktet exponerar faktiskt använt fordonsprotokoll. Adapterteknik visas under adaptern när den är känd. |
| Spänning | Statusraden visar adapterrapporterad spänning via `READ_VBATT` när exakt en session kan tillskrivas värdet. Översikten visar ECU-spänningen från befintlig OBD-II-läsning som ett separat värde. |
| Senaste Auto Scan | VIN och ECU-antal kommer från svarsresultat med giltigt VIN. Felkodsantal visas för positiva fynd. Ett nollvärde i den äldre resultatmodellen kan även betyda en misslyckad läsning och visas därför som obekräftat. |
| Senaste session | Tidpunkt då en session faktiskt öppnades under aktuell programkörning. |
| AI-bedömning | Sammanfattning från befintlig AI-vy, märkt som en bedömning. En tom analys visas som ett tomt tillstånd. |

## Logotyp och ändrade filer

- Originalet är en geometrisk krets med en diagnostikpuls. [Mörk SVG](../../src/AudiAI.App/Assets/Brand/diagcore-dark.svg) · [Ljus SVG](../../src/AudiAI.App/Assets/Brand/diagcore-light.svg) · [Symbol som SVG](../../src/AudiAI.App/Assets/Brand/diagcore-icon.svg).
- Rasterfilerna är `diagcore-dark.png`, `diagcore-light.png`, `diagcore-icon.png` och `diagcore-splash.png`. Windows-ikonen `diagcore.ico` innehåller 16, 20, 24, 32, 40, 48, 64, 128 och 256 px. [Grafik](../../src/AudiAI.App/Assets/Brand/)
- Arbetsytan finns i `MainWindow.xaml`, `MainWindow.xaml.cs` och `Views/DashboardView.xaml`. Teman och återanvändbara stilar finns i `Themes/`. `Views/UiErrorDialog.xaml` äger den tematiserade felrutan.
- `App.xaml` mappar de befintliga vyerna Auto Scan, Readiness, Freeze Frame och ECU Identification. De återställda vyerna använder gemensamma tabell-, text- och färgresurser. Äldre vyers färgreferenser följer nu det valda temat.
- `MainViewModel`, `NavigationEntry`, `DashboardViewModel`, `InterfacesViewModel` och `AutoScanViewModel` levererar UI-tillstånd. `Services/UiTheme.cs`, `LocalizationService` och språkresurserna hanterar presentation. `VehicleProfile` har ett valfritt plattformsfält.
- Regressionerna finns i [ViewXamlTests](../../tests/AudiAI.Tests/ViewXamlTests.cs) och [ViewModelTests](../../tests/AudiAI.Tests/ViewModelTests.cs).

### Filförteckning

| Sökväg | Ändrade eller skapade filer |
|---|---|
| `src/AudiAI.App/` | `App.xaml`, `App.xaml.cs`, `AudiAI.App.csproj`, `MainWindow.xaml`, `MainWindow.xaml.cs` |
| `src/AudiAI.App/Assets/Brand/` | `diagcore-dark.svg`, `diagcore-light.svg`, `diagcore-icon.svg`, `diagcore-dark.png`, `diagcore-light.png`, `diagcore-icon.png`, `diagcore.ico`, `diagcore-splash.png` |
| `src/AudiAI.App/Resources/` | `Strings.resx`, `Strings.en.resx` |
| `src/AudiAI.App/Services/` | `AppPaths.cs`, `LocalizationService.cs`, `UiTheme.cs` |
| `src/AudiAI.App/Themes/` | `Buttons.xaml`, `Cards.xaml`, `Colors.xaml`, `Colors.Light.xaml`, `Controls.xaml`, `Typography.xaml`, `Workspace.xaml` |
| `src/AudiAI.App/ViewModels/` | `AutoScanViewModel.cs`, `DashboardViewModel.cs`, `InterfacesViewModel.cs`, `MainViewModel.cs`, `MainViewModel.Workspace.cs`, `NavigationEntry.cs` |
| `src/AudiAI.App/Views/` | `AdaptationsView.xaml`, `AiMechanicView.xaml`, `AutoScanView.xaml`, `ControlUnitsView.xaml`, `DashboardView.xaml`, `ECUCodingView.xaml`, `EcuIdentificationView.xaml`, `FaultCodesView.xaml`, `FreezeFrameView.xaml`, `HardwareView.xaml`, `LiveDataView.xaml`, `ObdIIView.xaml`, `PlaceholderView.xaml`, `ReadinessView.xaml`, `ReportsView.xaml`, `SettingsView.xaml`, `UiErrorDialog.xaml`, `UiErrorDialog.xaml.cs`, `VehicleView.xaml` |
| `src/AudiAI.Core/` och `src/AudiAI.Vehicle/` | `Models/VehicleProfile.cs`, `AudiA3_8P_Bgu.cs` |
| `tests/AudiAI.Tests/` | `ViewModelTests.cs`, `ViewXamlTests.cs` |
| `docs/` | `product/ui-1-diagcore-ai.md`, `product/ui-ux-design-system.md`, `knowledge-base/known-issues.md` |

## Verifiering

- Release-bygget av `AudiAIDiagnostic.sln` gav noll fel och noll varningar. Slutbygget ligger i `artifacts/ui-1-build/Release` eftersom ett tidigare appfönster höll den ordinarie körfilen låst.
- 504 offlinetester passerade i `AudiAI.Tests`. Det opt-in-fall som startar en separat publicerad bryggprocess ingick ej. WPF-provet laddar verkliga resurser, navigerar genom tillgängliga sidor, kontrollerar de återställda vytyperna i båda teman och verifierar att planerade funktioner är spärrade.
- Kombinationerna 1280×800, 1920×1080 och 2560×1440 vid effektiv 100, 150 och 200 procents skalning verifierades med WPF-layoutprov. Det testet omvandlar pixlar till tillgängliga DIP och kontrollerar navigationsläge och innehållsyta. En separat skrivbordsgranskning bekräftade verklig rendering och navigation. Testning av Windows faktiska DPI-växling mellan skärmar återstår.
- Git-diffen för UI-1:s spårade kod- och testområden omfattar 40 filer, 1 491 tillägg och 793 borttag. Den jämförelsen mot HEAD innehåller även tidigare lokala OBD-II-ändringar i samma filer. De nya UI-filerna och dokumenten ligger i arbetskopian. `git diff --check` passerade. Grenen är `master`, utan nya commits.

## Nästa godkännandepunkt

UI-2 omfattar Auto Scan, ECU-topologi, felkoder och livedata. Första delen är att ge Auto Scan resultat som bär aktiv sessionsidentitet, protokoll och bevis per ECU. Topologin kan därefter visa faktiska noder och tydligt skilja mellan obesvarad, oskannad och verifierat svarande ECU. Full lokalisering av äldre vyer, Windows High Contrast och kompletterande DPI-prov hör till den fortsatta kvalitetsfasen.
