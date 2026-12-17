# HW-09 · Gate C · VIN via OBD-II (Mode 09), endast om det stöds
#
# Normal appkörning. Anslut VAS 6154-raden, öppna OBD-II och tryck
# "Läs VIN (Mode 09)" en gång.
#
# Protokollkrav som appen själv kontrollerar:
#   Mode 09 PID 0x00 läses först. PID 0x02 efterfrågas bara om bitmappen annonserar
#   det. En ECU som inte annonserar VIN får ingen VIN-förfrågan alls.
#
# Förutsättningar:
#   HW-04 godkänt. UDS-VIN är INTE en förutsättning för detta test.
#
# Godkännandekriterier:
#   Antingen en 17-teckens VIN som matchar chassit, eller ett tydligt EJ STÖDD.
#   En ofullständig eller felaktig sträng är ett fel, inte ett godkännande.

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateC' -TestId 'hw09'

Write-Host '=== HW-09 · VIN via OBD-II (Mode 09) ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ.' -ForegroundColor Yellow
Write-Host 'Anslut VAS 6154-raden, öppna OBD-II och tryck "Läs VIN (Mode 09)" en gång.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @("--qualify-obd2-vas", "--qualify-scenario", "HW09")

Write-EvidenceHint -TestId 'HW-09' -DataDirectory $data `
    -Description 'VIN via OBD-II (Mode 09 PID 0x02), endast när PID 00-bitmappen annonserar den'
