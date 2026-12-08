# Design: Dual-interface diagnostic sessions (J2534 + VAS 6154)

**Datum:** 2026-12-08  
**Status:** Utkast — väntar på godkännande  
**Projekt:** AUDI AI DIAGNOSTIC (fas 3)

---

## 1. Intent och varför

Användaren vill att både den kopplade MongoosePro JLR-adaptern (J2534, x86-driver) och VAS 6154A-kabeln (USB/RNDIS, dubbelläge USB eller DoIP) ska kunna användas för diagnostik mot bilen.

I dag:
- MongoosePro JLR: drivrutinen laddas, `PassThruOpen` svarar `STATUS_NOERROR`, men ingen kanal kan öppnas och inga meddelanden kan skickas.
- VAS 6154A: upptäcks som nätverksadapter (`192.168.13.69`), men ingen kommunikation är byggd.

Den befintliga arkitekturen har separata interfaces (`IJ2534Interface`, `IVAS6154Interface`) och en tom `IDiagnosticSession`. Nästa steg är att göra sessionerna verkliga, utan att rucka på säkerhetsbeslutet att bridge-protokollet (`ping/open/close/connect/disconnect`) är skrivskyddat och inte innehåller message read/write.

---

## 2. Mål

- En `IDiagnosticSession`-implementation för J2534 som körs i en 32-bit process och anropar `PassThruOpen`/`Connect` via P/Invoke. Läsning av diagnostikmeddelanden kommer i fas 4.
- En `IDiagnosticSession`-implementation för VAS 6154 som körs i 64-bit processen direkt över TCP/IP (DoIP), med fallback till USB-läge.
- **Ingen blandning av kablar:** J2534-session och VAS-session är helt separata implementationer. En session använder aldrig både J2534 och VAS samtidigt.
- **Användarval eller automatisk igenkänning:** användaren kan manuellt välja vilket gränssnitt som ska användas (likt VCTool), eller så väljs det tillgängliga gränssnittet automatiskt om bara ett är kopplat.
- Ingen skrivning till fordonet förrän en senare fas explicit lägger till verifierat write-stöd.
- All hårdvarukommunikation hålls utanför UI-projektet (`AudiAI.App` får inte referera till vendor-DLL eller socket-kod direkt).
- Tester körs utan riktig hårdvara (simulator, fakes, inspelade svar).

---

## 3. Icke-mål

- Ingen ECU-flashing, ingen immobilizer, ingen security access, ingen actuator-aktivering, ingen `clearDTC` via UI eller protokoll.
- Ingen J2534 `write` i `AudiAI.Bridge32 --bridge --simulate` (protokollet förblir `ping/open/close/connect/disconnect`).
- Ingen automatisk anslutning vid uppstart; användaren väljer gränssnitt och öppnar sessionen medvetet.
- Ingen dependency på ODIS eller annan VW-programvara.
- Ingen sammanslagen session som använder både J2534 och VAS samtidigt.

---

## 4. Begränsningar (constraints)

- `AudiAI.Bridge32` är x86 (self-contained, publicerad till `artifacts\bridge32`). 64-bit testhost kan inte referera till det.
- `AudiAI.Core` har inga projekt- eller paketreferenser.
- Ingen bibliotekrefererar WPF eller applikationslagret.
- All hårdvarukommunikation utanför UI-projektet.
- VAS-kabeln har två lägen: USB (äldre bilar) och DoIP/TCP (nyare bilar). Samma fysiska kabel, olika kommunikationssätt.
- DoIP-port 13400 lyssnar inte just nu (förmodligen tändning av / bil ej kopplad). Test av VAS-session måste kunna köras utan riktig kabel.

---

## 5. Approach (vald)

**Approach 2, variant A: Separata diagnostik-sessioner, olika vägar; VAS session är auto-detektiv.**

Två implementationer av `IDiagnosticSession`, helt åtskilda:

1. **J2534DiagnosticSession** — körs i en separat 32-bit process. Anropar `PassThruOpen`/`Connect` via P/Invoke mot den registrerade J2534-DLL:en (`monpj432.dll` för MongoosePro).
2. **Vas6154DiagnosticSession** — körs i 64-bit appen. Försöker först DoIP (TCP till enhetens IP på port 13400). Om det misslyckas faller den tillbaka till USB-läge.

**Gränssnittsval (likt VCTool):**

- Om bara ett gränssnitt är tillgängligt väljs det automatiskt.
- Om båda är tillgängliga visas de som separata, valbara alternativ i UI. Användaren väljer vilket som ska öppnas.
- Det går inte att öppna båda samtidigt. En session är alltid kopplad till exakt ett gränssnitt.
- Valet sparas inte som standardinställning utan görs varje gång användaren ansluter.

Båda sessionerna implementeras i `AudiAI.Communication` (eller nytt projekt om det passar bättre), inte i `AudiAI.App`.

Varför inte Approach 1 (utöka bridge-protokollet med read/write): det bryter mot det befintliga medvetna beslutet att bridge-protokollet är skrivskyddat och inte innehåller message read/write. Det beslutet står kvar.

Varför inte Approach 3 (PDU API för VAS): Volkswagen PDU API finns på disk, men är outvärderat och introducerar vendor-dependency. DoIP/TCP först är enklare och håller koden i egna händer.

---

## 6. De delar av "hur" som är beslutade

| Del | Beslut |
|---|---|
| J2534-process | Separat 32-bit process, inte `Bridge32` som det ser ut idag (Bridge32 har `--bridge --simulate` och `--probe` men ingen read/write). |
| VAS-läge 1 (DoIP) | TCP/IP socket direkt i 64-bit appen, ingen 32-bit inblandad. |
| VAS-läge 2 (USB) | Auto-fallback i samma session. Exakt USB-beteende (COM-port? annan adapter?) utreds vid implementation. |
| Read/write | Inte i denna fas. Sessionen öppnar och stänger; läsning av diagnostikmeddelanden kommer i fas 4. |
| Teststrategi | J2534-session testas mot simulator (eller en 32-bit fake). VAS-session testas mot fakes och inspelade TCP-svar, inte mot riktig kabel. |

---

## 7. Vad som lämnas till byggaren (övriga beslut som krävs)

- Hur 64-bit appen startar och pratar med den 32-bit J2534-processen (stdin/stdout, namngiven pipe, eller utökad bridge).
- Vad "USB-läge" betyder konkret för VAS-kabeln: COM-port, annan nätverksadapter, eller något annat i Enhetshanteraren. Detta avgör om USB-fallbacket kan vara en enkel socket eller behöver egen drivrutin/DLL.
- Var sessionerna ska placeras: `AudiAI.Communication` eller nytt projekt (t.ex. `AudiAI.Communication.Sessions`).
- Hur `IDiagnosticSession` exponeras i DI och kopplas till UI:ns gränssnittsval (manuell väljare eller automatisk igenkänning).
- Hur UI:t visar tillgängliga gränssnitt som separata, valbara alternativ (likt VCTool).
- Felhantering när bridge-processen dör eller VAS-enheten försvinner från nätverket.

---

## 8. Godkännande

Denna design täcker vad som ska byggas och varför. Nästa steg efter godkännande är en plan (`writing-plans`), sedan implementation.

**För att godkänna:** svara att designen ser ut som avsett, eller peka på vad som behöver ändras innan något kodas.
