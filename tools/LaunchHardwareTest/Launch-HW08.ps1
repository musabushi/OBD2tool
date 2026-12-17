# HW-08 · Gate C · Läsning av lagrade felkoder (Mode 03)
#
# Normal appkörning. Anslut VAS 6154-raden, öppna OBD-II och tryck
# "Bekräftade DTC (Mode 03)" en gång. Endast läsning; inget rensas.
#
# Protokollkrav som appen själv kontrollerar före Mode 03:
#   Mode 01 PID 0x01 måste besvaras (OBD-kvalificering) och dess felkodsantal
#   jämförs med Mode 03-svarets count-byte. Avvikelse rapporteras som fel i stället
#   för att en felkod visas. Tomt svar är ett giltigt resultat (inga lagrade koder).
#
# Förutsättningar:
#   HW-04 godkänt (OBD-transporten kvalificerad).
#
# Godkännandekriterier:
#   Antingen "0 felkoder" eller en lista med giltiga P/C/B/U-koder,
#   och antalet stämmer med Mode 01 PID 0x01.

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateC' -TestId 'hw08'

Write-Host '=== HW-08 · Lagrade felkoder (Mode 03) ===' -ForegroundColor Cyan
Write-Host 'Tändning PÅ.' -ForegroundColor Yellow
Write-Host 'Anslut VAS 6154-raden, öppna OBD-II och tryck "Bekräftade DTC (Mode 03)" en gång.' -ForegroundColor Yellow
Write-Host 'Rensa INTE felkoder.' -ForegroundColor Red

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @("--qualify-obd2-vas", "--qualify-scenario", "HW08")

Write-EvidenceHint -TestId 'HW-08' -DataDirectory $data `
    -Description 'Läsning av lagrade felkoder (Mode 03) med Mode 01 PID 0x01-korscheck'
