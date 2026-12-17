# HW-03 · Gate B · Kontrollerad återanslutning
#
# Kör appens kvalificeringsläge --qualify-vw-tp20-ecu01-reconnect:
#   kanalstart 1 -> en läsning av ECU 01 (1A 9B) -> ordnad nedkoppling
#   -> 2 s paus -> kanalstart 2 -> en läsning av ECU 01 (1A 9B) -> ordnad nedkoppling.
# Exakt två kanalstarter och två läsningar; skillnader mellan identifieringarna loggas.
#
# Förutsättningar:
#   HW-01 och HW-02 godkända.
#   VAS 6154A via USB, tändning PÅ, motor AV, ingen annan klient ansluten.
#
# Godkännandekriterier:
#   Båda identifieringarna är lika, båda nedkopplingarna är ordnade,
#   inga 0x11-fel och inget kvarlämnat modulhandtag.
#
# STOPPREGEL: starta inte en tredje gång i samma körning; läget är avsiktligt begränsat.

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateB' -TestId 'hw03'

Write-Host '=== HW-03 · TP2.0 kontrollerad återanslutning ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ, motor AV. Tryck Anslut på VAS 6154-raden en gång.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @('--qualify-vw-tp20-ecu01-reconnect')

Write-EvidenceHint -TestId 'HW-03' -DataDirectory $data `
    -Description 'TP2.0 kontrollerad återanslutning: två kanalstarter, två 1A 9B-läsningar, två ordnade nedkopplingar'
