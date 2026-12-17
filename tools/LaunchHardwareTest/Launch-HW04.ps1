# HW-04 · Gate C · OBD-II-transportkvalificering och PID-stöd
#
# Normal appkörning. Anslut VAS 6154-raden och öppna fliken OBD-II.
# Tryck "Läs alla PIDs": tjänsten läser först stödda-PID-bitmapparna i ordning
#   0x00 -> 0x20 -> 0x40 -> 0x60 (stoppar vid första icke-stödda block)
# och läser därefter enbart de sensorer som ECU:n faktiskt annonserar, sekventiellt.
# Ingen pollning sker och ingen PID efterfrågas utan att stödbitmappen tillåter det.
#
# Förutsättningar:
#   HW-01..HW-03 godkända (D-PDU-sessionen fungerar).
#   Tändning PÅ, motor AV.
#
# Godkännandekriterier:
#   PID 0x00 besvaras, 0x0C och 0x05 finns med i den annonserade mappningen,
#   0x42 rapporteras bara om 0x40-blocket annonserar det, och inga ogiltiga svar visas.
#
# STOPPREGEL: om PID 0x00 inte besvaras är OBD-transporten inte kvalificerad.
#   Gå inte vidare till HW-05..HW-09.

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateC' -TestId 'hw04'

Write-Host '=== HW-04 · OBD-II transportkvalificering + PID-stöd ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ, motor AV.' -ForegroundColor Yellow
Write-Host 'Anslut VAS 6154-raden, öppna OBD-II och tryck "Läs alla PIDs".' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @("--qualify-obd2-vas", "--qualify-scenario", "HW04")

Write-EvidenceHint -TestId 'HW-04' -DataDirectory $data `
    -Description 'OBD-II transportkvalificering: PID 00/20/40/60-kedja och läsning av enbart annonserade PIDs'
