# MCP-inventering för Codex

**Verifierad i lokal konfiguration 12 december 2026.** Följande poster hittades i OpenCodes respektive Codex användarinställningar. **Obekräftad.** Status för serveranslutning och tillgängliga metoder i en ny session. Den här inventeringen omfattar explicita MCP-poster i konfigurationsfilerna. Codex kan dessutom exponera verktyg via sin klient, plugins och anslutna appar.

| Server | Konfiguration och roll | Rekommendation för projektet |
|---|---|---|
| Context7 | OpenCode, fjärrkonfigurerad dokumentationsserver | Valfri för versionsspecifika biblioteksfrågor. Använd officiella standarder och leverantörskällor för fordonsprotokoll. Använd offentliga, sanerade frågor. |
| SolidCraft | OpenCode och Codex, lokal CAD-integration | Relevant om en uppgift uttryckligen gäller CAD. WPF och adapter-API har inget beroende till den. |
| REA | OpenCode, lokalt Node-kommando under `mcp.servers` | Ingen del av normal utveckling. Bedöm ett uttryckligt, avgränsat analysbehov separat och börja med källkod samt offentlig dokumentation. |
| `node_repl` | Codex, lokal REPL-integration | Valfri för isolerad dataanalys och dokumentkontroller där PowerShell eller Python är mindre praktiskt. |
| `headroom` | Codex, lokal konfigurationspost | Ingen uppgiftsspecifik roll etablerad. Lämna utanför projektets krav tills funktion och nytta har verifierats. |

**Beslut för Fas 0.** Repo-färdigheterna och kunskapsbasen ska fungera med lokala filer och ordinarie byggverktyg. MCP kan väljas per uppgift. Projektet kräver ingen ny server eller ändring av användarens MCP-inställningar.

Lokala källor är OpenCodes `opencode.json` och `opencode.jsonc` samt Codex `config.toml` i användarprofilen. Dokumentera servernamn och roll. Återge aldrig tokens, lösenord eller andra konfigurationshemligheter. [OpenCode MCP](https://opencode.ai/docs/mcp-servers) · [Context7 för OpenCode](https://context7.com/docs/clients/opencode) · [Codex och MCP](https://developers.openai.com/blog/openai-for-developers-2025)
