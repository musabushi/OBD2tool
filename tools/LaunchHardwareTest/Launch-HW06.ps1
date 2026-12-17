# HW-06 · Gate C · Styrdonsspänning (Mode 01 PID 0x42)
#
# Normal appkörning. Anslut VAS 6154-raden, öppna OBD-II och tryck
# "Styrdonsspänning" en gång. PID 0x42 ligger i 0x41-0x60-blocket och är därför
# bara tillgängligt om 0x20-mappen annonserar PID 0x40 och 0x40-mappen annonserar 0x42.
# "Läs alla PIDs" (HW-04) går den kedjan; knappen lämnar inget svar om PID 0x42 inte annonseras.
#
# Förutsättningar:
#   HW-04 godkänt och PID 0x42 annonserad i 0x40-blocket.
#   Tändning PÅ.
#
# Godkännandekriterier:
#   Spänning ungefär 12-14 V vid tändning PÅ.
#   Om PID 0x42 inte annonseras rapporteras EJ STÖDD (inte fel och inte en gissning).

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateC' -TestId 'hw06'

Write-Host '=== HW-06 · Styrdonsspänning (PID 0x42) ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ.' -ForegroundColor Yellow
Write-Host 'Anslut VAS 6154-raden, öppna OBD-II och tryck "Styrdonsspänning" en gång.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @("--qualify-obd2-vas", "--qualify-scenario", "HW06")

Write-EvidenceHint -TestId 'HW-06' -DataDirectory $data `
    -Description 'Enskild läsning av styrdonsspänning (Mode 01 PID 0x42) när 0x40-blocket annonserar den'
