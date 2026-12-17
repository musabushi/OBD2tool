# HW-05 · Gate C · Kylvätsketemperatur (Mode 01 PID 0x05)
#
# Normal appkörning. Anslut VAS 6154-raden, öppna OBD-II och tryck
# "Kylvätsketemperatur" en gång. En förfrågan, ingen pollning.
#
# Förutsättningar:
#   HW-04 godkänt och PID 0x05 annonserad i PID 0x00-mappen.
#   Tändning PÅ.
#
# Godkännandekriterier:
#   Ett trovärdigt värde i °C som ligger nära motorns faktiska temperatur.
#   Om PID 0x05 inte annonseras ska testet rapporteras som EJ STÖDD, inte som fel.

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateC' -TestId 'hw05'

Write-Host '=== HW-05 · Kylvätsketemperatur (PID 0x05) ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ.' -ForegroundColor Yellow
Write-Host 'Anslut VAS 6154-raden, öppna OBD-II och tryck "Kylvätsketemperatur" en gång.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @("--qualify-obd2-vas", "--qualify-scenario", "HW05")

Write-EvidenceHint -TestId 'HW-05' -DataDirectory $data `
    -Description 'Enskild läsning av kylvätsketemperatur (Mode 01 PID 0x05)'
