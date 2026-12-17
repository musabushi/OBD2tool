# HW-11 · Gate D · MongoosePro JLR mätvärden (endast annonserade PIDs)
#
# Normal appkörning. Anslut MongoosePro JLR-raden, öppna OBD-II och läs
# kylvätsketemperatur, styrdonsspänning och motorvarvtal en gång vardera.
# Bara PIDs som 0x00/0x20/0x40-kedjan annonserar får begäras.
#
# Förutsättningar:
#   HW-10 godkänt. Motor i gång för varvtalsmätningen.
#
# Godkännandekriterier:
#   Samma trovärdiga värden som över VAS 6154A, eller ett tydligt EJ STÖDD per PID.
#   Avvikelse mellan adaptrarna är ett fynd, inte ett godkännande.

. (Join-Path $PSScriptRoot '_common.ps1')

$null = Assert-DiagCoreJ2534Host
$data = New-DiagCoreSessionDirectory -Gate 'gateD' -TestId 'hw11'

Write-Host '=== HW-11 · MongoosePro JLR mätvärden ===' -ForegroundColor Cyan
Write-Host 'Motor i gång för varvtal.' -ForegroundColor Red
Write-Host 'Anslut MongoosePro JLR-raden och läs kylvätska, spänning och varvtal en gång vardera.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @("--qualify-obd2-j2534", "--qualify-scenario", "HW11")

Write-EvidenceHint -TestId 'HW-11' -DataDirectory $data `
    -Adapter 'MongoosePro JLR (J2534)' -Transport 'J2534 ISO15765 500 kbit/s' `
    -Description 'J2534 mätvärden: kylvätsketemperatur, styrdonsspänning och motorvarvtal för annonserade PIDs'
