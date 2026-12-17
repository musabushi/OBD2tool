# Produktprogram för universell VAG-diagnostik

**Beslutsunderlag • 13 december 2026.** Underlaget utgår från commit `51e8aaa` och de lokala, ännu ej committade Fas 1A-ändringarna. Märkesbredden är ett produktmål. Driftstöd publiceras per verifierad kombination av fordon, ECU, funktion och adapter.

## Föreslaget beslut

Behåll WPF, MVVM och SQLite under den stegvisa migrationen. Prioritera en tillförlitlig läsande diagnoskedja med ursprungsbevis före bredare täckning. Första fysiska kontrollen är den redan förberedda, separata VAS 6154A-provplanen. Den kräver uttryckligt tillstånd. A3 8P/BGU är referensfordon för just provet.

| Underlag | Läs för |
|---|---|
| [Produktvision](product-vision.md) | Målgrupp, produktlöfte, framgångsmått |
| [Produktkrav](prd.md) | Prioriterade arbetsflöden och acceptanskrav |
| [Målarkitektur](../architecture/target-architecture.md) | Komponentgränser, dataflöde, åtkomst |
| [Adapterarkitektur](../architecture/adapter-architecture.md) | Upptäckt, kapabiliteter, native-värdar |
| [Protokollarkitektur](../architecture/protocol-architecture.md) | Protokolllager, status och referenser |
| [Fordons- och ECU-databas](../architecture/vehicle-ecu-database.md) | Identitet, topologi, definitioner, historik |
| [UI/UX-designsystem](ui-ux-design-system.md) | WPF-inventering och desktopkoncept |
| [Produktidentiteter](branding-concepts.md) | Tre namn, paletter och ikonkoncept |
| [Hårdvarumatris](../architecture/hardware-compatibility.md) | Stödstatus och nästa bevis per adapter |
| [Utvecklingsplan](development-roadmap.md) | Faser, beroenden, godkännanden |
| [Migreringsstrategi](../architecture/migration-strategy.md) | Stegvis övergång, kontinuitet, återställning |
| [Test och validering](../architecture/testing-validation-strategy.md) | Källkrav, regressioner, provnivåer |

För en ny Codex-uppgift, börja i [utvecklingsplanen](development-roadmap.md#arbetsform-och-codex-kvot) och öppna fasens underlag samt den normala kodvägen. [Projektregler](../../AGENTS.md) · [Kunskapsbas](../knowledge-base/README.md)

Lokala versions- och installationsuppgifter för ODIS, VCTool och VCDS har kontrollerats som kompletterande referenser. [Lokala diagnosreferenser](../knowledge-base/local-diagnostic-references.md)
