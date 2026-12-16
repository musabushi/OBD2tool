# HW-01 · Gate A · Omedelbar TP2.0-nedkoppling efter ECU-identifikation
#
# Kör appens kvalificeringsläge --qualify-vw-tp20-ecu01:
#   kanalstart -> exakt en läsning av ECU 01 (1A 9B) -> omedelbar ordnad nedkoppling.
# Automatisk pollning är avstängd och en andra läsning avvisas i samma körning.
#
# Förutsättningar:
#   VAS 6154A via USB, VW D-PDU OS 34.0.0, tändning PÅ, motor AV.
#   Ingen annan diagnostikklient (ODIS/VCDS) ansluten.
#   DiagCore AI är ombyggd i Release efter senaste ändringen.
#
# Godkännandekriterier:
#   ECU 01 identifierad som SIMOS71 06A906033EH H03 9429 (katalogprofil är inte bevis).
#   Inga 0x11-fel, stabilt modulhandtag, STOPCOMM slutar i ONLINE/terminalstatus,
#   alla native-anrop returnerar 0.
#
# STOPPREGEL: om D-PDU inte öppnas ska du INTE fortsätta till nästa test.
#   Kontrollera också i apploggen att sessionen öppnades via D-PDU API och att ingen
#   rad "D-PDU API: <fel>" finns – den raden betyder tyst fallback till USB/TCP och
#   ogiltigförklarar hela Gate A.

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateA' -TestId 'hw01'

Write-Host '=== HW-01 · TP2.0 omedelbar nedkoppling ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ, motor AV. Tryck Anslut på VAS 6154-raden när appen öppnas.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @('--qualify-vw-tp20-ecu01')

Write-EvidenceHint -TestId 'HW-01' -DataDirectory $data `
    -Description 'TP2.0 kanalstart, en 1A 9B-läsning av ECU 01 och omedelbar ordnad nedkoppling'
