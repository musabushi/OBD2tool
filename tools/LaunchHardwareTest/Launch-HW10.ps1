# HW-10 · Gate D · MongoosePro JLR (J2534) fysisk kvalificering
#
# Normal appkörning. Välj MongoosePro JLR-raden och tryck Anslut.
# Appen startar den publicerade 32-bitarsvärden (artifacts\j2534host) som laddar
# den registrerade vendor-DLL:en och öppnar en ISO15765-kanal.
# Öppna sedan OBD-II och tryck "Läs alla PIDs" en gång.
#
# Förutsättningar:
#   HW-01..HW-04 godkända.
#   Publicerad x86-värd finns (skriptet kontrollerar det).
#   MongoosePro JLR ansluten via USB, tändning PÅ, motor AV.
#   Ingen annan klient på bussen.
#
# Godkännandekriterier:
#   Värden startar, DLL laddas, kanalen öppnas och PID 0x00 besvaras.
#   Inget UDS-antagande: UDS-kompatibilitet verifieras separat i HW-12.
#
# STOPPREGEL: om värden inte startar eller kanalen inte öppnas ska Gate D avbrytas.
#   Appen faller aldrig automatiskt över till en annan adapter för J2534.

. (Join-Path $PSScriptRoot '_common.ps1')

$null = Assert-DiagCoreJ2534Host
$data = New-DiagCoreSessionDirectory -Gate 'gateD' -TestId 'hw10'

Write-Host '=== HW-10 · MongoosePro JLR (J2534) ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ, motor AV.' -ForegroundColor Yellow
Write-Host 'Anslut MongoosePro JLR-raden och tryck "Läs alla PIDs" under OBD-II.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @("--qualify-obd2-j2534", "--qualify-scenario", "HW10")

Write-EvidenceHint -TestId 'HW-10' -DataDirectory $data `
    -Adapter 'MongoosePro JLR (J2534)' -Transport 'J2534 ISO15765 500 kbit/s' `
    -Description 'J2534 fysisk kvalificering: värdstart, DLL-laddning, kanalöppning och PID 0x00'
