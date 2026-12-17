# HW-12 · Gate D · MongoosePro JLR felkoder och VIN (läsning)
#
# Normal appkörning. Anslut MongoosePro JLR-raden och läs:
#   - "Bekräftade DTC (Mode 03)" en gång (med Mode 01 PID 0x01-korscheck)
#   - "Läs VIN (Mode 09)" en gång, endast om PID 00 annonserar PID 0x02
#
# Förutsättningar:
#   HW-10 godkänt.
#
# Godkännandekriterier:
#   Felkodslistan stämmer med HW-08 och VIN stämmer med HW-09 (om båda stöds).
#   UDS antas INTE fungera över J2534; appen använder OBD-läsning här.

. (Join-Path $PSScriptRoot '_common.ps1')

$null = Assert-DiagCoreJ2534Host
$data = New-DiagCoreSessionDirectory -Gate 'gateD' -TestId 'hw12'

Write-Host '=== HW-12 · MongoosePro JLR felkoder och VIN ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ.' -ForegroundColor Yellow
Write-Host 'Anslut MongoosePro JLR-raden, läs bekräftade DTC och därefter VIN.' -ForegroundColor Yellow
Write-Host 'Rensa INTE felkoder.' -ForegroundColor Red

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @("--qualify-obd2-j2534", "--qualify-scenario", "HW12")

Write-EvidenceHint -TestId 'HW-12' -DataDirectory $data `
    -Adapter 'MongoosePro JLR (J2534)' -Transport 'J2534 ISO15765 500 kbit/s' `
    -Description 'J2534 läsning av lagrade felkoder (Mode 03) och VIN (Mode 09) när de annonseras'
