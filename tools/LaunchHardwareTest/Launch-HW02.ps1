# HW-02 · Gate B · Hållbar TP2.0-session i 60 sekunder
#
# Kör appens kvalificeringsläge --qualify-vw-tp20-ecu01-sustained:
#   kanalstart -> exakt en läsning av ECU 01 (1A 9B) -> 60 s vila utan extra trafik
#   -> ordnad nedkoppling. Ingen automatisk pollning och ingen andra läsning.
#
# Förutsättningar:
#   HW-01 godkänt (D-PDU-sessionen fungerar).
#   VAS 6154A via USB, tändning PÅ, motor AV, ingen annan klient ansluten.
#
# Godkännandekriterier:
#   Sessionen står kvar 60 s utan att modulhandtag eller CLL-status ändras,
#   inga 0x11-fel och nedkopplingen är ordnad (STOPCOMM -> ONLINE/OFFLINE).
#
# STOPPREGEL: tappa inte sessionen manuellt; låt 60 s passera.

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateB' -TestId 'hw02'

Write-Host '=== HW-02 · TP2.0 hållbar session 60 s ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ, motor AV. Tryck Anslut på VAS 6154-raden och rör inget på 60 s.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @('--qualify-vw-tp20-ecu01-sustained')

Write-EvidenceHint -TestId 'HW-02' -DataDirectory $data `
    -Description 'TP2.0 hållbar session: en 1A 9B-läsning, 60 s vila utan trafik, ordnad nedkoppling'
