# UI/UX och designsystem

## Granskning av befintlig WPF-app

UI-1:s genomförda förändringar och kontroller finns i [DiagCore AI UI-1](ui-1-diagcore-ai.md). Tabellen nedan dokumenterar baslinjen som föregick arbetet.

Granskningen omfattade `MainWindow.xaml`, applikationsresurserna, samtliga 18 vyers XAML, sex temadictionaries, ViewModel-kopplingar samt sv/en-resurserna. Detta var en statisk granskning. Rendering, användbarhet, DPI och fysisk session ska verifieras i UI-fasen.

| Vyer | Nuläge och åtgärd i målbilden |
|---|---|
| Dashboard, Vehicle | Översikt och profilbaserad fordonsinformation finns. Samla identitetskälla, aktuell profil, ECU-status och senaste session i en arbetsyta. |
| Hardware | Adaptertabell och anslutningsflöde finns. Visa upptäckt, öppen länk och verifierat ECU-svar som separata steg, med blockeringsorsak och tydligt adapterbyte. |
| Control Units | Lokalt VAG-etikettbibliotek med katalogsökning och export. Ändra navigationen så att katalogsökning och faktisk ECU-topologi har egna ingångar. |
| OBD-II, Fault Codes | OBD-läsning respektive UDS-felkodsläsning har befintliga arbetsflöden. Behåll transport- och tjänstekontext vid presentation av felkoder. |
| Auto Scan, Readiness, Freeze Frame, ECU Identification | Har separata vyfiler och navigeringsobjekt. WPF-mallar saknas i den granskade `App.xaml`. Reparera kopplingen och pröva varje vy via normal navigation på STA. |
| Live Data | Befintlig polling och LiveCharts-graf ger grund för vidareutveckling. Lägg till datagap, källa, enhet, begränsad buffert och hjälp för tangentbord. |
| AI Mechanic | Befintlig analysvy blir dockbar assistent med egen observationspanel. Bevara offline-regler och visa externa dataval per analys. |
| Reports | Sökning och sidning finns. Export behöver knytas till sparad sessionssnapshot och verifierad PDF-generator. |
| ECU Coding, Adaptations | UI finns med platshållaråtgärder. Legitim framtida skrivfunktion får egen ingång efter policy- och behörighetskontroll. |
| Settings, Placeholder | Inställningar visar miljöinformation. Lägg till språk- och temaval. Platshållarvyn används för tydligt otillgängliga funktioner utan att lova stöd. |

Skalet har minsta bredd 1100 DIP, fast sidokolumn med kollapsfunktion, symboler och emoji i menyn samt hårdkodade etiketter. Temat bygger på delade resurser och har hårdkodade användningar i vyerna. Filresurser för sv/en finns. Befintliga etiketter och navigation behöver fullständiggöras för konsistent lokalisering. Batteriindikering visas i skalet. En ny statusrad ska skilja adapterrapporterad spänning från ECU-avläst spänning. [Skal](../../src/AudiAI.App/MainWindow.xaml) · [Navigation](../../src/AudiAI.App/ViewModels/MainViewModel.cs) · [Appmallar](../../src/AudiAI.App/App.xaml) · [Teman](../../src/AudiAI.App/Themes/) · [Lokalisering](../../src/AudiAI.App/Services/LocalizationService.cs)

## Ny arbetsyta

```text
┌ Fordon · identifieringskälla ─ Adapter · USB ─ Länk ─ ECU-status ─ Spänning ┐
│ Översikt  │ Scan och ECU-topologi       │ Detaljer / AI-assistent          │
│ Auto Scan │ Gateway ─ klassad buss ─ ECU│ Källor, DTC, mätvärden, hypoteser │
│ ECU       │ Tabellvy / grafvy           │ Föreslagna kontroller           │
│ Live      │ Filtrera, fokusera, jämför   │ Tidsstämpel och bevisnivå        │
│ Historik  │ Session och export          │ Öppna / fäll ihop panel          │
└───────────┴─────────────────────────────┴──────────────────────────────────┘
```

- **Anslutning och fordon.** Visa vald adapter, fysisk anslutning, öppen länk och verifierad ECU med separata tillstånd. Spänning visar källa, enhet och uppdateringstid. Uteblivet värde visas som saknat, och tidigare mätning markeras inaktuell. Visa identifieringens källa och skillnaden mellan läst och manuellt valt fordon.
- **Grafisk ECU-topologi.** Placera gateways och bussar i egna grupper. Markera observerade, förväntade och ej svarande noder med etikett och form. Erbjud zoom, sökning, fokus på vald nod och en synkroniserad listvy med tangentbordsstöd. Visa okända samband utan att rita påhittade kanter.
- **Livevärden.** Synkroniserad graf och tabell, namngivna axlar, färg och linjetyp per serie, synliga luckor vid avbrott och en pausknapp för vyn. Visa frågeintervall, observerad mätfrekvens och utvald källa. Separera paus av graf från stopp av ECU-polling.
- **AI-panel.** Visa belägg, osäkerhet och föreslagen kontroll. Klick på en källa fokuserar rätt observation i sessionen. En verifierad kontroll eller diagnosåtgärd startas via sitt eget användarflöde. Visa offline-/leverantörsläge tydligt.

## Teman, typografi och layout

Förslag till semantiska tokens. Statusfärger kombineras med text och ikon.

| Roll | Ljust | Mörkt |
|---|---|---|
| Arbetsyta | `#F5F7FA` | `#101722` |
| Kort och panel | `#FFFFFF` | `#172231` |
| Primär text | `#152435` | `#E7EFF6` |
| Sekundär text | `#344D64` | `#AEBFD2` |
| Länk, fokus och accent | `#315B9E` | `#84B4FF` |
| Verifierad | `#186446` | `#8CE0BA` |
| Partiell eller väntande | `#874A08` | `#FFC777` |
| Fel eller blockerad | `#A51E35` | `#FFA5B1` |

Använd Segoe UI Variable när tillgänglig och Segoe UI som reserv. Föreslagen skala är 12/14/16/20/28 DIP. Använd tabellsiffror och monospaced stil för råa identifierare. Arbeta med 4/8/12/16/24/32 DIP som avståndsskala. Använd ett enhetligt vektorikonbibliotek eller egna enkla ikoner med dokumenterad licens. Ge ikonknappar tillgängliga namn och verktygstips.

Föreslagna WPF-brytningar beräknas på tillgänglig bredd i DIP. Från 1360 visas sidokolumn, huvudvy och detaljpanel. Vid 1050–1359 kollapsas sidokolumnen eller detaljpanelen. Under 1050 får detaljer en separat dockad eller staplad vy, med kärnflöden provade ned till 900 DIP. Använd dynamiska resurser för teman, respektera High Contrast, håll fokus synligt och virtualisera stora tabeller. [Microsoft WPF UI Automation](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/ui-automation-of-a-wpf-custom-control) · [Tillgänglighetsrekommendationer](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/accessibility-best-practices)

## Acceptans

- Sv/en täcker menyer, status, fel, fält, enheter och PDF. Använd resursnycklar, rätt datum-/decimalformat och stabila identifierare oberoende av språk.
- Verifiera båda teman och High Contrast, tangentbord och skärmläsarvänliga tillstånd. Prova 900/1100/1440 DIP och 100/150/200 % DPI. Lång text, datagap, tomma och partiella sessioner ska kunna läsas utan avklippta primära kontroller.
- Kontrollera alla befintliga navigationsobjekt med verkliga WPF-resurser. Visa endast åtgärder med rätt effektiv kapabilitet. Verifiera manuell resa från anslutning till delresultat och export. [Teststrategi](../architecture/testing-validation-strategy.md)
